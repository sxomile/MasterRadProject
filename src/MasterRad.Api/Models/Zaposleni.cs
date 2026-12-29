namespace MasterRad.Api.Models;

/// <summary>An employee as written to the database. The supervisor is mandatory and may be the employee.</summary>
public record Zaposleni(int Sifra, string Ime, string Prezime, int NadredjeniSifra);

/// <summary>An employee as read from the database, together with the supervisor.</summary>
public record ZaposleniDetails(int Sifra, string Ime, string Prezime, Nadredjeni Nadredjeni);

public record Nadredjeni(int Sifra, string Ime, string Prezime);
