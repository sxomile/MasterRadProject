namespace MasterRad.Api.Models;

/// <summary>A supplier. Drzava has a value exactly when the supplier is foreign.</summary>
public record Dobavljac(
    int Sifra,
    string Naziv,
    string? Adresa,
    string? Vrsta,
    string? Mesto,
    string Tip,
    string? Drzava);

/// <summary>Values of the type discriminator, as defined in the DDL.</summary>
public static class TipDobavljaca
{
    public const string Domaci = "D";
    public const string Strani = "S";
}
