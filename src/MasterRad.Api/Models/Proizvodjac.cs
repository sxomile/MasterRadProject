namespace MasterRad.Api.Models;

/// <summary>A manufacturer as written to the database. The id is ignored on insert, because the database assigns it.</summary>
public record Proizvodjac(
    int ProizvodjacId,
    string Naziv,
    string? SkraceniNaziv,
    string? Telefon,
    string? Email,
    string? WebSajt,
    int? GodinaOsnivanja,
    string? Delatnost,
    bool? StatusAktivan);

/// <summary>A manufacturer as read from the database, with its seat history from the oldest to the newest.</summary>
public record ProizvodjacDetails(
    int ProizvodjacId,
    string Naziv,
    string? SkraceniNaziv,
    string? Telefon,
    string? Email,
    string? WebSajt,
    int? GodinaOsnivanja,
    string? Delatnost,
    bool? StatusAktivan,
    IReadOnlyList<SedisteDetails> Sedista);
