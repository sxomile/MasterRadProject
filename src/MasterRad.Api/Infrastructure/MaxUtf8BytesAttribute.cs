using System.ComponentModel.DataAnnotations;
using System.Text;

namespace MasterRad.Api.Infrastructure;

/// <summary>
/// Limits a string to the size of its VARCHAR(n) column. With the UTF-8 collation, n counts bytes,
/// so a letter such as 'č' takes two. MongoDB has no such limit, so it is checked before either database.
/// </summary>
public class MaxUtf8BytesAttribute(int maxBytes)
    : ValidationAttribute($"The {{0}} field must not exceed {maxBytes} bytes in UTF-8.")
{
    public override bool IsValid(object? value) =>
        value is not string text || Encoding.UTF8.GetByteCount(text) <= maxBytes;
}
