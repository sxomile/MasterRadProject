using System.ComponentModel.DataAnnotations;
using MasterRad.Api.Infrastructure;

namespace MasterRad.Api.Dtos;

public class GenerisanjePodatakaRequest
{
    [Range(1, 10_000_000)]
    public int BrojStudenata { get; init; } = 50;

    [Range(1, 9_999_999)]
    public int BrojMesta { get; init; } = 20;
}

public class UnosStudenataRequest
{
    [Range(1, 1_000_000)]
    public int BrojStudenata { get; init; } = 10;
}

public class IzmenaPrebivalistaRequest
{
    [Required, MaxUtf8Bytes(13)]
    public string PocetniMb { get; init; } = "";

    [Required, MaxUtf8Bytes(13)]
    public string KrajnjiMb { get; init; } = "";

    [Required, MaxUtf8Bytes(12)]
    public string NoviPttBroj { get; init; } = "";
}

public record PodaciResponse(long BrojStudenata, long BrojMesta, double TrajanjeMs);
