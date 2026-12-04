using VianaHub.Global.Gerit.Domain.Services.Identity;

namespace VianaHub.Global.Gerit.Tests.UserRoles;

public sealed class UserRoleAuthorizationPolicyTests
{
    public static IEnumerable<object[]> AssignmentMatrix =>
    [
        ["Admin", "Admin", true], ["Admin", "BackOffice", true], ["Admin", "Manager", true], ["Admin", "Operator", true],
        ["BackOffice", "Admin", false], ["BackOffice", "BackOffice", false], ["BackOffice", "Manager", true], ["BackOffice", "Operator", true],
        ["Manager", "Admin", false], ["Manager", "BackOffice", false], ["Manager", "Manager", false], ["Manager", "Operator", true],
        ["Operator", "Admin", false], ["Operator", "BackOffice", false], ["Operator", "Manager", false], ["Operator", "Operator", false]
    ];

    [Theory]
    [MemberData(nameof(AssignmentMatrix))]
    public void CanManage_ImplementsApprovedActorToDestinationMatrix(string actorRole, string destinationRole, bool expected)
    {
        var targetRole = actorRole == "Admin" ? "Operator" : actorRole switch
        {
            "BackOffice" => "Manager",
            "Manager" => "Operator",
            _ => null
        };

        var result = UserRoleAuthorizationPolicy.CanManage(
            actorUserId: 10,
            targetUserId: 20,
            actorRoleName: actorRole,
            targetRoleName: targetRole,
            destinationRoleName: destinationRole,
            hasCurrentPermission: true);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("BackOffice", "Admin")]
    [InlineData("BackOffice", "BackOffice")]
    [InlineData("Manager", "Manager")]
    public void CanManage_DeniesSelfAndPeersOrHigherTargets(string actorRole, string targetRole)
    {
        Assert.False(UserRoleAuthorizationPolicy.CanManage(10, 10, actorRole, "Operator", "Operator", true));
        Assert.False(UserRoleAuthorizationPolicy.CanManage(10, 20, actorRole, targetRole, "Operator", true));
    }

    [Fact]
    public void CanManage_DeniesAdminSelfManagement()
    {
        Assert.False(UserRoleAuthorizationPolicy.CanManage(10, 10, "Admin", "Admin", "Operator", true));
    }

    [Fact]
    public void CanManage_AllowsAdminToManageAnotherAdmin()
    {
        Assert.True(UserRoleAuthorizationPolicy.CanManage(10, 20, "Admin", "Admin", "Operator", true));
    }

    [Fact]
    public void CanManage_AllowsUnassignedTargetForAnAuthorizedDestination()
    {
        Assert.True(UserRoleAuthorizationPolicy.CanManage(10, 20, "Manager", null, "Operator", true));
    }

    [Theory]
    [InlineData("CUSTOM_ADMIN", "Operator")]
    [InlineData("Admin", "CUSTOM_ROLE")]
    [InlineData("Manager", "Admin")]
    public void CanManage_DeniesUnknownProfilesAndHigherDestinations(string actorRole, string destinationRole)
    {
        Assert.False(UserRoleAuthorizationPolicy.CanManage(10, 20, actorRole, null, destinationRole, true));
    }

    [Fact]
    public void CanManage_RequiresPersistedResourceGrant()
    {
        Assert.False(UserRoleAuthorizationPolicy.CanManage(10, 20, "Admin", "Operator", "Manager", false));
    }
}
