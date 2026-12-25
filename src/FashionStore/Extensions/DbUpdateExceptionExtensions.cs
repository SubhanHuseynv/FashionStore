using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FashionStore.Extensions;

public static class DbUpdateExceptionExtensions
{
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>Sətir başqa cədvəldə istifadə olunur. RESTRICT əlaqələri üçün PostgreSQL 18 ayrıca kod (23001) qaytarır.</summary>
    public static bool IsForeignKeyViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation };
}
