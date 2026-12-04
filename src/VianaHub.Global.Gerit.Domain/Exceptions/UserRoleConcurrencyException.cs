namespace VianaHub.Global.Gerit.Domain.Exceptions;

/// <summary>
/// Indicates that SQL Server aborted a user-role operation as a deadlock victim.
/// The transaction is rolled back by SQL Server; callers may retry the request explicitly.
/// </summary>
public sealed class UserRoleConcurrencyException(Exception? innerException = null)
    : Exception("A concurrent user role operation prevented completion.", innerException);
