using System.Globalization;
using Google.Protobuf;
using Romsg;
using Ro3Emu.Bot;
using Ro3Emu.Server.Accounts;
using Ro3Emu.Server.Game;
using Ro3Emu.Server.Maps;

namespace Ro3Emu.Tests;

public sealed class GmKillTests : IAsyncLifetime
{
    private const int Monster = 16320001;
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private SyntheticHost? _host;
    private SyntheticHost Host => _host ?? throw new InvalidOperationException("Test host has not started.");
    private GameLoop Loop => Host.Service<GameLoop>();
    private GameSession Session(BotClient bot) => Host.Service<SessionRegistry>().All().Single(s => s.Account == bot.Account);
    private static long RoleId(GameSession player) => player.Role?.Id ?? throw new InvalidOperationException("Role has not entered.");

    public async Task InitializeAsync()
    {
        _host = await SyntheticHost.StartAsync(o => o.GmAccounts = ["alice"]);
        Host.Service<RewardService>().ResolveKillForTest = (_, _) => ([(1000000, 2)], 3, 4);
    }

    public async Task DisposeAsync() { if (_host != null) await _host.DisposeAsync(); }

    private Task<MonsterUnit> Spawn(BotClient bot, RuntimeMapKey? runtime = null) => Loop.InvokeAsync(async () =>
    {
        var session = Session(bot);
        var unit = await Host.Service<MonsterService>().SpawnSingleAsync(runtime ?? session.RuntimeMap, Monster,
            new MapPoint(session.Position.X, session.Position.Y, session.Position.Z, 0));
        Assert.NotNull(unit);
        return unit;
    });

    private static async Task<T> Next<T>(BotClient bot, uint id, MessageParser<T> parser, Func<T, bool>? match = null)
        where T : IMessage<T> => parser.ParseFrom((await bot.Inbox.WaitAsync(e => e.IsGame(id)
            && (match == null || match(parser.ParseFrom(e.Body))), Wait)).Body);

    private static async Task<GeneralGMProcRsp> Kill(BotClient bot, string target)
    {
        await bot.SendGameAsync(GmCommands.GeneralProcGm, new GeneralGMProcReq
        { GmType = GmOpEnum.GmKillEntity, ParamString = target });
        return await Next(bot, GmCommands.GeneralProcGm, GeneralGMProcRsp.Parser);
    }

    private long SavedItems(GameSession player) => Host.Service<ItemStore>().Load(RoleId(player))
        .Where(i => i.Entry == 1000000).Sum(i => i.Stack);

    [Fact]
    public async Task PanelKillPublishesDeathAndCreditsOneDurableReward()
    {
        await using var alice = await Host.InWorldAsync("Alice");
        await using var bob = await Host.InWorldAsync("Bob");
        var player = Session(alice);
        var monster = await Spawn(alice);
        long before = SavedItems(player);
        int callbacks = 0;
        await Loop.InvokeAsync(() =>
        {
            Host.Service<CombatService>().Killed.Add((source, target) =>
            { if (source == player && target == monster) callbacks++; return Task.CompletedTask; });
            return Task.CompletedTask;
        });
        Assert.Equal(0, (await Kill(alice, monster.Uid.ToString(CultureInfo.InvariantCulture))).Result);
        var corpse = await Next(bob, CombatService.EntityBaseChange, EntityBase.Parser, e => e.Uuid == (ulong)monster.Uid);
        Assert.Equal(EntityState.Dead, corpse.State);
        Assert.True(monster.Dead);
        Assert.True(monster.DeathDurable);
        Assert.Equal(0, monster.Hp);
        Assert.Equal(before + 2, SavedItems(player));
        Assert.Equal(1, callbacks);
        Assert.Equal(ErrorCodes.SkillTargetInvalid, (await Kill(alice, monster.Uid.ToString(CultureInfo.InvariantCulture))).Result);
        Assert.Equal(before + 2, SavedItems(player));
        Assert.Equal(1, callbacks);
    }

    [Fact]
    public async Task ChatKillUsesSelectedUidAndStopsOtherAttackers()
    {
        await using var alice = await Host.InWorldAsync("Alice");
        await using var bob = await Host.InWorldAsync("Bob");
        await alice.JoinChatAsync("4_1");
        var monster = await Spawn(alice);
        await Loop.InvokeAsync(() =>
        {
            Session(bob).Attack = new AttackLoop { Target = monster, SkillId = 0, NextSwingMs = long.MaxValue };
            return Task.CompletedTask;
        });
        await alice.SendGameAsync(CombatService.LockEnemy, new LockEnemyReq { EnemyId = monster.Uid });
        await alice.SendChatAsync("4_1", 2, "!kill", channelIndex: 4);
        Assert.Contains($"Killed monster {monster.Uid}",
            (await Next(alice, GmCommands.BroadcastNotify, BroadCastNotify.Parser)).Content);
        Assert.True(monster.Dead);
        Assert.Null(Session(bob).Attack);
        var ended = await Next(bob, CombatService.SkillEnd, SkillEndNotify.Parser);
        Assert.Equal(SkillInterruptedInfo.Types.SkillInterruptType.LockerInvalid, ended.InterruptedInfo.Type);
    }

    [Fact]
    public async Task RefusesUnauthorizedMalformedSelfAndForeignRoomTargets()
    {
        await using var alice = await Host.InWorldAsync("Alice");
        await using var bob = await Host.InWorldAsync("Bob");
        var monster = await Spawn(alice);
        Assert.Equal(ErrorCodes.NoPermission, (await Kill(bob, monster.Uid.ToString(CultureInfo.InvariantCulture))).Result);
        string[] invalid = ["-1", "nonsense", "1,2", "99999999999999999999999999"];
        foreach (string input in invalid)
            Assert.Equal(ErrorCodes.Parameter, (await Kill(alice, input)).Result);
        Assert.Equal(ErrorCodes.FeatureUnavailable, (await Kill(alice, "0")).Result);
        Assert.Equal(ErrorCodes.FeatureUnavailable, (await Kill(alice, "")).Result);
        Assert.Equal(ErrorCodes.FeatureUnavailable, (await Kill(alice, RoleId(Session(alice)).ToString(CultureInfo.InvariantCulture))).Result);
        Assert.Equal(ErrorCodes.SkillTargetInvalid, (await Kill(alice, RoleId(Session(bob)).ToString(CultureInfo.InvariantCulture))).Result);
        var foreign = await Spawn(alice, RuntimeMapKey.Private(SyntheticData.Town, 999));
        Assert.Equal(ErrorCodes.SkillTargetInvalid, (await Kill(alice, foreign.Uid.ToString(CultureInfo.InvariantCulture))).Result);
        Assert.False(monster.Dead);
        Assert.False(foreign.Dead);
        Assert.False(Session(alice).Dead);
        Assert.False(Session(bob).Dead);
    }

    [Fact]
    public async Task FailedRewardCommitRestoresMonsterAndRetryPaysOnce()
    {
        await using var alice = await Host.InWorldAsync("Alice");
        var player = Session(alice);
        var monster = await Spawn(alice);
        long beforeHp = monster.Hp, beforeItems = SavedItems(player);
        var accounts = Host.Service<AccountStore>();
        FixtureSql.Execute(accounts, """
            CREATE TRIGGER gm_kill_fail BEFORE INSERT ON operation_receipt
            WHEN NEW.command_kind='monster-kill' BEGIN SELECT RAISE(ABORT, 'kill rollback'); END
            """);
        Assert.Equal(ErrorCodes.Unknown, (await Kill(alice, monster.Uid.ToString(CultureInfo.InvariantCulture))).Result);
        Assert.False(monster.Dead);
        Assert.False(monster.DeathDurable);
        Assert.Equal(beforeHp, monster.Hp);
        Assert.Equal(beforeItems, SavedItems(player));
        FixtureSql.Execute(accounts, "DROP TRIGGER gm_kill_fail");
        Assert.Equal(0, (await Kill(alice, monster.Uid.ToString(CultureInfo.InvariantCulture))).Result);
        Assert.True(monster.Dead);
        Assert.Equal(beforeItems + 2, SavedItems(player));
    }
}
