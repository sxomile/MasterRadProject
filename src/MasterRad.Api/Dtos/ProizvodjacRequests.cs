using System.ComponentModel.DataAnnotations;
using MasterRad.Api.Infrastructure;

namespace MasterRad.Api.Dtos;

public abstract class ProizvodjacRequest
{
    [Required, MaxUtf8Bytes(100)]
    public string Naziv { get; init; } = "";

    [MaxUtf8Bytes(50)]
    public string? SkraceniNaziv { get; init; }

    [MaxUtf8Bytes(30)]
    public string? Telefon { get; init; }

    [MaxUtf8Bytes(100)]
    public string? Email { get; init; }

    [MaxUtf8Bytes(200)]
    public string? WebSajt { get; init; }

    public int? GodinaOsnivanja { get; init; }

    [MaxUtf8Bytes(100)]
    public string? Delatnost { get; init; }
}

public class CreateProizvodjacRequest : ProizvodjacRequest
{
    /// <summary>True when left out, like DEFAULT 1 in the DDL.</summary>
    public bool? StatusAktivan { get; init; } = true;
}

public class UpdateProizvodjacRequest : ProizvodjacRequest
{
    /// <summary>Null when left out, like every other optional field: a column default applies only to inserts.</summary>
    public bool? StatusAktivan { get; init; }
}

public class CreateSedisteRequest
{
    [Required, MaxUtf8Bytes(12)]
    public string PttBroj { get; init; } = "";

    [Required]
    public DateOnly? Od { get; init; }
}
