using System.ComponentModel.DataAnnotations;
using MasterRad.Api.Infrastructure;
using MasterRad.Api.Models;

namespace MasterRad.Api.Dtos;

public class UpdateProizvodRequest : IValidatableObject
{
    private const string Min = "-99999999.99";
    private const string Max = "99999999.99";

    [Required, MaxUtf8Bytes(100)]
    public string Naziv { get; init; } = "";

    /// <summary>D = part, S = assembly. Cannot be changed later.</summary>
    [Required, RegularExpression("^[DS]$", ErrorMessage = "The Vrsta field must be 'D' (part) or 'S' (assembly).")]
    public string Vrsta { get; init; } = "";

    /// <summary>Required for a part, not allowed for an assembly. Rounded to two decimals.</summary>
    [Range(typeof(decimal), Min, Max, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Tezina { get; init; }

    /// <summary>Required for a part, not allowed for an assembly. Rounded to two decimals.</summary>
    [Range(typeof(decimal), Min, Max, ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? Cena { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Vrsta == VrstaProizvoda.Deo && (Tezina is null || Cena is null))
        {
            yield return new ValidationResult("A part must have a weight and a price.", [nameof(Tezina), nameof(Cena)]);
        }

        if (Vrsta == VrstaProizvoda.Sklop && (Tezina is not null || Cena is not null))
        {
            yield return new ValidationResult(
                "An assembly cannot have a weight or a price.", [nameof(Tezina), nameof(Cena)]);
        }
    }
}

public class CreateProizvodRequest : UpdateProizvodRequest
{
    [Required]
    public int? Sifra { get; init; }
}

public class UpdateStavkaRequest
{
    [Required, Range(1, int.MaxValue)]
    public int? Kolicina { get; init; }
}

public class CreateStavkaRequest : UpdateStavkaRequest
{
    /// <summary>The component: a part or another assembly.</summary>
    [Required]
    public int? ProizvodSifra { get; init; }
}
