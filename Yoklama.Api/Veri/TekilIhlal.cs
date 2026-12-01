using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Yoklama.Api.Veri;

internal static class TekilIhlal
{
    private const int SqliteConstraint = 19;
    private const int SqliteConstraintPrimaryKey = 1555;
    private const int SqliteConstraintUnique = 2067;

    /// <summary>
    /// Eşzamanlı iki istek aynı tekil indekse yazmaya çalıştıysa true. "Önce kontrol et, sonra ekle" arasında
    /// kalan yarış penceresini veritabanı kapatır; çağıran bu durumda mevcut kaydı döndürür ya da anlamlı bir hata verir.
    /// </summary>
    public static bool Mi(DbUpdateException hata) =>
        hata.InnerException is SqliteException { SqliteErrorCode: SqliteConstraint } s
        && s.SqliteExtendedErrorCode is SqliteConstraintUnique or SqliteConstraintPrimaryKey;
}
