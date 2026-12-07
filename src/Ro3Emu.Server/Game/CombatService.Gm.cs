using Romsg;
using Ro3Emu.Server.Maps;

namespace Ro3Emu.Server.Game;

public sealed partial class CombatService
{
    /// <summary>GmKillEntity (30300, op 30). Reward attribution and ordinary kill hooks are (inferred):
    /// the client establishes the target UID and death intent, not the original server's reward policy.</summary>
    internal async Task<int> GmKillMonsterAsync(GameSession player, long targetId)
    {
        if (player.Role is not { } role || player.SceneLoading || player.WorldState.SceneRecoveryRequired || player.Dead
            || player.Attachment?.Cancelled == true || !_sessions.All().Contains(player)) return ErrorCodes.SkillBadState;
        if (player.VisibleUnits.OfType<MonsterUnit>().FirstOrDefault(m => m.Uid == targetId) is not { } monster
            || monster.Removed || monster.Hp <= 0 || !CanHitMonster(player, monster)) return ErrorCodes.SkillTargetInvalid;
        var attachment = player.Attachment;
        long generation = player.SceneGeneration, scene = player.WorldScene, before = monster.Hp;
        bool Current() => ReferenceEquals(player.Role, role) && ReferenceEquals(player.Attachment, attachment)
            && player.SceneGeneration == generation && player.WorldScene == scene && !player.SceneLoading
            && _sessions.All().Contains(player);
        monster.Hp = 0; // reserve the lethal hit before the ordinary durable reward barrier
        try
        {
            await SettleMonsterHitAsync(player, monster, before, before);
            if (monster.Hp > 0) return ErrorCodes.FeatureUnavailable; // e.g. the training-dummy owner restored HP
            foreach (var handler in MonsterDamageApplied.Handlers)
            {
                if (!Current()) break;
                try { await handler(player, monster, before); }
                catch (Exception error) { LogGmDamageCallbackFailed(_log, error, monster.Uid); }
            }
            return 0;
        }
        finally
        {
            if (monster.Hp == 0 && monster.DeathDurable)
            {
                await PublishRetainedLethalHitAsync(player, role, attachment, generation, scene, monster);
                await StopKilledTargetAttacksAsync(monster);
            }
        }
    }

    private async Task StopKilledTargetAttacksAsync(MonsterUnit monster)
    {
        GameSession[] attackers = [.. _sessions.All().Where(s => s.Attack?.Target == monster)];
        foreach (var other in attackers)
        {
            other.Attack = null;
            if (other.Role is not { } role) continue;
            await other.SendGameAsync(SkillEnd, new SkillEndNotify
            {
                SrcID = role.Id, Type = SkillEndNotify.Types.SkillEndType.Interrupted,
                InterruptedInfo = new SkillInterruptedInfo { Type = SkillInterruptedInfo.Types.SkillInterruptType.LockerInvalid },
            });
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "GM monster damage callback failed for {Uid}")]
    private static partial void LogGmDamageCallbackFailed(ILogger logger, Exception error, long uid);
}
