using Moq;
using VianaHub.Global.Gerit.Application.Dtos.Request.Identity.UserRole;
using VianaHub.Global.Gerit.Application.Interfaces.Common;
using VianaHub.Global.Gerit.Application.Services.Identity;
using VianaHub.Global.Gerit.Domain.Entities.Identity;
using VianaHub.Global.Gerit.Domain.Interfaces.Base;
using VianaHub.Global.Gerit.Domain.Interfaces.Identity;
using VianaHub.Global.Gerit.Domain.Tools.Notifications;

namespace VianaHub.Global.Gerit.Tests.UserRoles;

public sealed class UserRoleUpdateServiceTests
{
    [Fact]
    public async Task Update_WhenLegacyDataHasMultipleAssociations_ReturnsConflictWithoutSelectingOne()
    {
        var domain = new Mock<IUserRoleDomainService>();
        domain.Setup(service => service.ReplaceRoleAsync(7, 10, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserRoleUpdateResult.MultipleAssociations);
        var assignments = new Mock<IUserRoleDataRepository>(MockBehavior.Strict);
        var users = new Mock<IUserDataRepository>();
        users.Setup(repository => repository.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity(7, "Test", "test@example.invalid", "hash", null, 1));
        var roles = new Mock<IRoleDataRepository>();
        roles.Setup(repository => repository.GetByIdAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RoleEntity(7, "Target", null, 1));
        var notify = new Mock<INotify>();
        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetMessage(It.IsAny<string>())).Returns("localized conflict");
        var service = new UserRoleAppService(domain.Object, assignments.Object, roles.Object, users.Object,
            notify.Object, localization.Object, Mock.Of<ICurrentUserService>(current => current.GetTenantId() == 7),
            Mock.Of<IFileValidationService>());

        var result = await service.UpdateAsync(10, new UpdateUserRoleRequest { RoleId = 20 }, CancellationToken.None);

        Assert.Null(result);
        notify.Verify(sink => sink.Add("localized conflict", 409), Times.Once);
        assignments.VerifyNoOtherCalls();
        domain.VerifyAll();
    }
}
