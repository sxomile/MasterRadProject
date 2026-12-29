using System.ComponentModel.DataAnnotations;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;

namespace MasterRad.Api.Dtos;

public class UpdateDobavljacRequest : IValidatableObject
{
    [Required, MaxUtf8Bytes(100)]
    public string Naziv { get; init; } = "";

    [MaxUtf8Bytes(200)]
    public string? Adresa { get; init; }

    [MaxUtf8Bytes(50)]
    public string? Vrsta { get; init; }

    /// <summary>Free text; not a reference to Mesto.</summary>
    [MaxUtf8Bytes(100)]
    public string? Mesto { get; init; }

    /// <summary>D = domestic, S = foreign.</summary>
    [Required, RegularExpression("^[DS]$", ErrorMessage = "The Tip field must be 'D' (domestic) or 'S' (foreign).")]
    public string Tip { get; init; } = "";

    /// <summary>Required for a foreign supplier, not allowed for a domestic one.</summary>
    [MaxUtf8Bytes(100)]
    public string? Drzava { get; init; }

    // Both databases enforce this rule as well; checking it here gives the same clear error for both.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var hasDrzava = !string.IsNullOrWhiteSpace(Drzava);

        if (Tip == TipDobavljaca.Strani && !hasDrzava)
        {
            yield return new ValidationResult("A foreign supplier must have a country.", [nameof(Drzava)]);
        }

        if (Tip == TipDobavljaca.Domaci && hasDrzava)
        {
            yield return new ValidationResult("A domestic supplier cannot have a country.", [nameof(Drzava)]);
        }
    }
}

public class CreateDobavljacRequest : UpdateDobavljacRequest
{
    [Required]
    public int? Sifra { get; init; }
}
