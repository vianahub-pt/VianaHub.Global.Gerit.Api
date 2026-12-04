using Moq;
using VianaHub.Global.Gerit.Application.Dtos.Request.Identity.UserRole;
using VianaHub.Global.Gerit.Application.Interfaces.Common;
using VianaHub.Global.Gerit.Application.Services.Identity;
using VianaHub.Global.Gerit.Domain.Entities.Identity;
using VianaHub.Global.Gerit.Domain.Exceptions;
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
        domain.Setup(service => service.ReplaceRoleAsync(7, 99, 10, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserRoleUpdateOperation(UserRoleUpdateResult.MultipleAssociations));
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
        var current = new Mock<ICurrentUserService>();
        current.Setup(value => value.GetTenantId()).Returns(7);
        current.Setup(value => value.GetAuthenticatedUserId()).Returns(99);
        var service = new UserRoleAppService(domain.Object, assignments.Object, roles.Object, users.Object,
            notify.Object, localization.Object, current.Object,
            Mock.Of<IFileValidationService>());

        var result = await service.UpdateAsync(10, new UpdateUserRoleRequest { RoleId = 20 }, CancellationToken.None);

        Assert.Null(result);
        notify.Verify(sink => sink.Add("localized conflict", 409), Times.Once);
        assignments.VerifyNoOtherCalls();
        domain.VerifyAll();
    }

    [Fact]
    public async Task Update_ReturnsCommittedAssociationSnapshotWithoutPostCommitRead()
    {
        var domain = new Mock<IUserRoleDomainService>();
        var committedSnapshot = new UserRolesEntity(7, 10, 20);
        domain.Setup(service => service.ReplaceRoleAsync(7, 99, 10, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserRoleUpdateOperation(UserRoleUpdateResult.Updated, committedSnapshot));
        var assignments = new Mock<IUserRoleDataRepository>(MockBehavior.Strict);
        assignments.Setup(repository => repository.GetByIdAsync(7, 10, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserRolesEntity(7, 10, 30)); // Model a later concurrent write after the PUT commit.
        var users = new Mock<IUserDataRepository>();
        users.Setup(repository => repository.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity(7, "Test", "test@example.invalid", "hash", null, 1));
        var roles = new Mock<IRoleDataRepository>();
        roles.Setup(repository => repository.GetByIdAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RoleEntity(7, "Target", null, 1));
        var current = new Mock<ICurrentUserService>();
        current.Setup(value => value.GetTenantId()).Returns(7);
        current.Setup(value => value.GetAuthenticatedUserId()).Returns(99);
        var service = new UserRoleAppService(domain.Object, assignments.Object, roles.Object, users.Object,
            Mock.Of<INotify>(), Mock.Of<ILocalizationService>(), current.Object, Mock.Of<IFileValidationService>());

        var response = await service.UpdateAsync(10, new UpdateUserRoleRequest { RoleId = 20 }, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Equal(20, response.RoleId);
        assignments.Verify(repository => repository.GetByIdAsync(7, 10, 20, It.IsAny<CancellationToken>()), Times.Never);
        domain.VerifyAll();
    }

    [Fact]
    public async Task Update_DoesNotReturnSuccessWhenRepositoryOmitsCommittedSnapshot()
    {
        var domain = new Mock<IUserRoleDomainService>();
        domain.Setup(service => service.ReplaceRoleAsync(7, 99, 10, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserRoleUpdateOperation(UserRoleUpdateResult.Updated));
        var users = new Mock<IUserDataRepository>();
        users.Setup(repository => repository.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity(7, "Test", "test@example.invalid", "hash", null, 1));
        var roles = new Mock<IRoleDataRepository>();
        roles.Setup(repository => repository.GetByIdAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RoleEntity(7, "Target", null, 1));
        var current = new Mock<ICurrentUserService>();
        current.Setup(value => value.GetTenantId()).Returns(7);
        current.Setup(value => value.GetAuthenticatedUserId()).Returns(99);
        var service = new UserRoleAppService(domain.Object, Mock.Of<IUserRoleDataRepository>(), roles.Object, users.Object,
            Mock.Of<INotify>(), Mock.Of<ILocalizationService>(), current.Object, Mock.Of<IFileValidationService>());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateAsync(10, new UpdateUserRoleRequest { RoleId = 20 }, CancellationToken.None));
    }

    [Fact]
    public async Task Update_DeadlockVictimIsReportedAsConflictNotGone()
    {
        var domain = new Mock<IUserRoleDomainService>();
        domain.Setup(service => service.ReplaceRoleAsync(7, 99, 10, 20, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UserRoleConcurrencyException());
        var users = new Mock<IUserDataRepository>();
        users.Setup(repository => repository.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity(7, "Test", "test@example.invalid", "hash", null, 1));
        var roles = new Mock<IRoleDataRepository>();
        roles.Setup(repository => repository.GetByIdAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RoleEntity(7, "Target", null, 1));
        var notify = new Mock<INotify>();
        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetMessage("Application.Service.UserRole.ConcurrentChange"))
            .Returns("concurrent change");
        var current = new Mock<ICurrentUserService>();
        current.Setup(value => value.GetTenantId()).Returns(7);
        current.Setup(value => value.GetAuthenticatedUserId()).Returns(99);
        var service = new UserRoleAppService(domain.Object, Mock.Of<IUserRoleDataRepository>(), roles.Object, users.Object,
            notify.Object, localization.Object, current.Object,
            Mock.Of<IFileValidationService>());

        var response = await service.UpdateAsync(10, new UpdateUserRoleRequest { RoleId = 20 }, CancellationToken.None);

        Assert.Null(response);
        notify.Verify(sink => sink.Add("concurrent change", 409), Times.Once);
    }

    [Fact]
    public async Task Update_AuthorizationDenialUsesLocalizedForbiddenMessage()
    {
        var domain = new Mock<IUserRoleDomainService>();
        domain.Setup(service => service.ReplaceRoleAsync(7, 99, 10, 20, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new UserRoleAuthorizationException());
        var users = new Mock<IUserDataRepository>();
        users.Setup(repository => repository.GetByIdAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity(7, "Test", "test@example.invalid", "hash", null, 1));
        var roles = new Mock<IRoleDataRepository>();
        roles.Setup(repository => repository.GetByIdAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RoleEntity(7, "Operator", null, 1));
        var notify = new Mock<INotify>();
        var localization = new Mock<ILocalizationService>();
        localization.Setup(service => service.GetMessage("Api.Authorization.Forbidden.Permission.Detail"))
            .Returns("localized forbidden");
        var current = new Mock<ICurrentUserService>();
        current.Setup(value => value.GetTenantId()).Returns(7);
        current.Setup(value => value.GetAuthenticatedUserId()).Returns(99);
        var service = new UserRoleAppService(domain.Object, Mock.Of<IUserRoleDataRepository>(), roles.Object,
            users.Object, notify.Object, localization.Object, current.Object, Mock.Of<IFileValidationService>());

        var result = await service.UpdateAsync(10, new UpdateUserRoleRequest { RoleId = 20 }, CancellationToken.None);

        Assert.Null(result);
        notify.Verify(sink => sink.Add("localized forbidden", 403), Times.Once);
    }
}
