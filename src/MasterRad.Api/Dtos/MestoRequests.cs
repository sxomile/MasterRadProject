using System.ComponentModel.DataAnnotations;
using MasterRad.Api.Infrastructure;

namespace MasterRad.Api.Dtos;

public class UpdateMestoRequest
{
    [Required, MaxUtf8Bytes(100)]
    public string Naziv { get; init; } = "";

    [Required, MaxUtf8Bytes(5)]
    public string Skracenica { get; init; } = "";
}

public class CreateMestoRequest : UpdateMestoRequest
{
    [Required, MaxUtf8Bytes(12)]
    public string PttBroj { get; init; } = "";
}
