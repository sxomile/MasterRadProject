namespace MasterRad.Api.Models;

/// <summary>A product as written to the database. Tezina and Cena have values exactly when it is a part.</summary>
public record Proizvod(int Sifra, string Naziv, string Vrsta, decimal? Tezina, decimal? Cena);

/// <summary>A product as read from the database. Stavke is null for a part and a list for an assembly.</summary>
public record ProizvodDetails(
    int Sifra,
    string Naziv,
    string Vrsta,
    decimal? Tezina,
    decimal? Cena,
    IReadOnlyList<StavkaDetails>? Stavke);

/// <summary>A component of an assembly (one row of Sastavnica).</summary>
public record Stavka(int SklopSifra, int ProizvodSifra, int Kolicina);

public record StavkaDetails(int ProizvodSifra, string Naziv, string Vrsta, int Kolicina);

/// <summary>Values of the type discriminator, as defined in the DDL.</summary>
public static class VrstaProizvoda
{
    public const string Deo = "D";
    public const string Sklop = "S";
}
