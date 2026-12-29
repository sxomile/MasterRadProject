namespace MasterRad.Api.Models;

/// <summary>The manufacturer's registered seat is at this place from the given date.</summary>
public record Sediste(int ProizvodjacId, string PttBroj, DateOnly Od);

public record SedisteDetails(Mesto Mesto, DateOnly Od);
