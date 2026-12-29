namespace MasterRad.Api.Models;

/// <summary>A student as written to the database; places are given by their keys.</summary>
public record Student(
    string Mb,
    string BrojIndeksa,
    string Ime,
    string Prezime,
    string Adresa,
    string PttBrojPrebivaliste,
    string? PttBrojRodnoMesto);

/// <summary>A student as read from the database, together with both places.</summary>
public record StudentDetails(
    string Mb,
    string BrojIndeksa,
    string Ime,
    string Prezime,
    string Adresa,
    Mesto Prebivaliste,
    Mesto? RodnoMesto);
