using System.ComponentModel.DataAnnotations;
using MasterRad.Api.Infrastructure;

namespace MasterRad.Api.Dtos;

public class UpdateNastavnikRequest
{
    [MaxUtf8Bytes(100)]
    public string? Ime { get; init; }

    [MaxUtf8Bytes(100)]
    public string? Prezime { get; init; }
}

public class CreateNastavnikRequest : UpdateNastavnikRequest
{
    [Required, MaxUtf8Bytes(13)]
    public string MaticniBroj { get; init; } = "";
}

public class UpdatePlataRequest
{
    /// <summary>Stored without a time zone. A value that includes one is converted to UTC first.</summary>
    [Range(typeof(DateTime), "1753-01-01", "9999-12-31T23:59:59.997", ParseLimitsInInvariantCulture = true)]
    public DateTime? DatumIsplate { get; init; }

    /// <summary>Rounded to four decimals.</summary>
    [Range(typeof(decimal), "-922337203685477.5808", "922337203685477.5807",
        ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Iznos { get; init; }
}

public class CreatePlataRequest : UpdatePlataRequest
{
    /// <summary>Sequential number within the teacher, chosen by the client.</summary>
    [Required]
    public int? RedniBroj { get; init; }
}
