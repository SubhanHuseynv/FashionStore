using System.Data.Common;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace FashionStore.Data;

/// <summary>
/// Bazaya çatmaq olmayanda növbəti 3 saniyədəki sorğular qoşulmanı gözləmir, dərhal xəta alır.
/// Əks halda bir səhifə (ayarlar, sessiya, məzmun, header) gözləməni bir neçə dəfə təkrarlayardı.
/// </summary>
public class DatabaseCircuit : DbConnectionInterceptor
{
    private static readonly long OpenFor = (long)TimeSpan.FromSeconds(3).TotalMilliseconds;
    private long _openUntil = long.MinValue; // Environment.TickCount64

    public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
    {
        ThrowIfOpen();
        return result;
    }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        ThrowIfOpen();
        return new(result);
    }

    public override void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData) => Record(eventData.Exception);

    public override Task ConnectionFailedAsync(DbConnection connection, ConnectionErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Record(eventData.Exception);
        return Task.CompletedTask;
    }

    /// <summary>Yalnız serverə çatmamaq sayılır. Səhv şifrə, dolu qoşulma hovuzu və ya ləğv olunmuş sorğu digər sorğuları dayandırmır.</summary>
    public void Record(Exception exception)
    {
        if (exception is NpgsqlException { InnerException: SocketException or TimeoutException } && !exception.Message.Contains("pool", StringComparison.OrdinalIgnoreCase))
            Volatile.Write(ref _openUntil, Environment.TickCount64 + OpenFor);
    }

    public void ThrowIfOpen()
    {
        if (Environment.TickCount64 < Volatile.Read(ref _openUntil)) throw new NpgsqlException("Baza bir az əvvəl cavab vermədi, qoşulma cəhdi edilmədi.");
    }
}
