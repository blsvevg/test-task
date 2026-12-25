using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TaskManagement.Domain;

namespace TaskManagement.Application.Tasks;

/// <summary>
/// Turns a create request into hashes, so that retries can be recognised without storing the key or the task text.
/// </summary>
internal static class IdempotencyHasher
{
    /// <summary>
    /// Hashes the idempotency key.
    /// </summary>
    /// <param name="idempotencyKey">Key sent by the client.</param>
    /// <returns>SHA-256 hash in hexadecimal form.</returns>
    public static string HashKey(string idempotencyKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey)));

    /// <summary>
    /// Hashes the content of a request.
    /// </summary>
    /// <remarks>
    /// The hash is keyed with the raw idempotency key, which is never stored. Someone with access to the database
    /// alone therefore cannot confirm a guess about the content.
    /// </remarks>
    /// <param name="command">Request to hash.</param>
    /// <returns>HMAC-SHA-256 in hexadecimal form.</returns>
    public static string HashContent(CreateTaskCommand command)
    {
        // JSON keeps field boundaries unambiguous, unlike plain concatenation.
        var content = JsonSerializer.SerializeToUtf8Bytes(
            new[] { TaskItem.NormalizeTitle(command.Title), command.Description, command.Status.ToString() });

        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(command.IdempotencyKey), content));
    }
}
