namespace MasterRad.Api.Models;

/// <summary>A weak entity: RedniBroj identifies a salary only within its teacher.</summary>
public record Plata(string MaticniBroj, int RedniBroj, DateTime? DatumIsplate, decimal? Iznos);

public record PlataDetails(int RedniBroj, DateTime? DatumIsplate, decimal? Iznos);
