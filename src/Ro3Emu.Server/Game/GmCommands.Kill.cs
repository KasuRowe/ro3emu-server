using Romsg;

namespace Ro3Emu.Server.Game;

public sealed partial class GmCommands
{
    // MG_Common.proto GmOpEnum.GmKillEntity; GMConfig[2013]._kScript / _kParameterName.
    private const int OpKillEntity = (int)GmOpEnum.GmKillEntity;

    private async Task<GeneralGMProcRsp> KillEntityAsync(GameSession session, string[] args)
    {
        if (args.Length != 1)
            return new() { Result = ErrorCodes.Parameter, ErrInfo = "Enter one monster's unique target ID (UID)." };
        long target = 0;
        if (!string.IsNullOrWhiteSpace(args[0]) && (!long.TryParse(args[0], System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out target) || target < 0))
            return new() { Result = ErrorCodes.Parameter, ErrInfo = "Enter one monster's unique target ID (UID)." };
        // GMConfig[2013]._iDes: blank/0 means self, not the selected monster. Only monster kills are supported.
        if (target == 0 || target == session.Role?.Id)
            return new() { Result = ErrorCodes.FeatureUnavailable, ErrInfo = "Self-kill is not supported. Enter a monster UID, or select a monster and type !kill in chat." };
        try
        {
            int result = await services.GetRequiredService<CombatService>().GmKillMonsterAsync(session, target);
            return new()
            {
                Result = result,
                ErrInfo = result == 0 ? $"Killed monster {target}."
                    : "Cannot kill that target. Select a living, visible monster in your current scene.",
            };
        }
        catch (Exception error)
        {
            LogKillFailed(log, error, target);
            return new() { Result = ErrorCodes.Unknown, ErrInfo = "Kill could not complete. Check the server log before retrying." };
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "GM kill of {Target} did not complete")]
    private static partial void LogKillFailed(ILogger logger, Exception error, long target);

    private async Task KillSelectedAsync(GameSession session, string[] args)
    {
        // Local test aid (inferred): selection is the client's 31029 LockEnemyReq.enemyId.
        // Keep the panel's explicit UID semantics; never turn its 0/self into a selected-target kill.
        if (args.Length == 0)
        {
            if (session.LockTarget <= 0) { await ReplyAsync(session, "Select a living monster first, or use !kill <target UID>."); return; }
            args = [session.LockTarget.ToString(System.Globalization.CultureInfo.InvariantCulture)];
        }
        await ReplyAsync(session, (await KillEntityAsync(session, args)).ErrInfo);
    }
}
