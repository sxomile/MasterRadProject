namespace MasterRad.Api.Models;

public record Nastavnik(string MaticniBroj, string? Ime, string? Prezime);

/// <summary>A teacher as read from the database, with all salaries ordered by their number.</summary>
public record NastavnikDetails(string MaticniBroj, string? Ime, string? Prezime, IReadOnlyList<PlataDetails> Plate);
