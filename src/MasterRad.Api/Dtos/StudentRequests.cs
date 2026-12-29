using System.ComponentModel.DataAnnotations;
using MasterRad.Api.Infrastructure;

namespace MasterRad.Api.Dtos;

public class UpdateStudentRequest
{
    [Required, MaxUtf8Bytes(9)]
    public string BrojIndeksa { get; init; } = "";

    [Required, MaxUtf8Bytes(100)]
    public string Ime { get; init; } = "";

    [Required, MaxUtf8Bytes(100)]
    public string Prezime { get; init; } = "";

    [Required, MaxUtf8Bytes(100)]
    public string Adresa { get; init; } = "";

    /// <summary>Mandatory place of residence.</summary>
    [Required, MaxUtf8Bytes(12)]
    public string PttBrojPrebivaliste { get; init; } = "";

    /// <summary>Optional birthplace.</summary>
    [MaxUtf8Bytes(12)]
    public string? PttBrojRodnoMesto { get; init; }
}

public class CreateStudentRequest : UpdateStudentRequest
{
    [Required, MaxUtf8Bytes(13)]
    public string Mb { get; init; } = "";
}
