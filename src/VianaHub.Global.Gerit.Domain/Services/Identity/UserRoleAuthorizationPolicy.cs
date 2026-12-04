namespace VianaHub.Global.Gerit.Domain.Services.Identity;

/// <summary>Applies the approved tenant role-assignment hierarchy.</summary>
public static class UserRoleAuthorizationPolicy
{
    private static readonly IReadOnlyDictionary<string, int> RoleRanks =
        new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Operator"] = 1,
            ["Manager"] = 2,
            ["BackOffice"] = 3,
            ["Admin"] = 4
        };

    public static bool CanManage(
        int actorUserId,
        int targetUserId,
        string? actorRoleName,
        string? targetRoleName,
        string? destinationRoleName,
        bool hasCurrentPermission)
    {
        if (!hasCurrentPermission || actorUserId <= 0 || targetUserId <= 0 || actorUserId == targetUserId)
            return false;

        if (!TryGetRank(actorRoleName, out var actorRank))
            return false;

        if (targetRoleName is not null)
        {
            if (!TryGetRank(targetRoleName, out var targetRank))
                return false;

            if (actorRank < RoleRanks["Admin"] && targetRank >= actorRank)
                return false;
        }

        if (destinationRoleName is null)
            return true;

        if (!TryGetRank(destinationRoleName, out var destinationRank))
            return false;

        return actorRank == RoleRanks["Admin"] || destinationRank < actorRank;
    }

    private static bool TryGetRank(string? roleName, out int rank)
    {
        if (roleName is not null && RoleRanks.TryGetValue(roleName, out rank))
            return true;

        rank = 0;
        return false;
    }
}
