using System.Security.Cryptography;
using System.Text;
using Application.Abstractions.Privacy;

namespace Infrastructure.Privacy;

public class VisitorHasher : IVisitorHasher
{
    public byte[] Hash(byte[] salt, string? clientAddress, string? userAgent)
    {
        var material = Encoding.UTF8.GetBytes($"{clientAddress}\n{userAgent}");
        return HMACSHA256.HashData(salt, material);
    }
}