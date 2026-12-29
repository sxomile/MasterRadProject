using System.ComponentModel.DataAnnotations;

namespace MasterRad.Api.Dtos;

public class UpdateZaposleniRequest
{
    // These columns are NVARCHAR, which counts characters and not bytes.
    [Required, MaxLength(100)]
    public string Ime { get; init; } = "";

    [Required, MaxLength(100)]
    public string Prezime { get; init; } = "";

    /// <summary>Mandatory. The first employee is entered as their own supervisor.</summary>
    [Required]
    public int? NadredjeniSifra { get; init; }
}

public class CreateZaposleniRequest : UpdateZaposleniRequest
{
    [Required]
    public int? Sifra { get; init; }
}
