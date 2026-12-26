using Backend.Constants;

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Backend.DTOs.Application;

public sealed class UpdateApplicationStatusDto
{
    [JsonRequired]
    [EnumDataType(typeof(ApplicationStatus))]
    [JsonConverter(typeof(JsonStringEnumConverter<ApplicationStatus>))]
    public ApplicationStatus Status { get; set; }
}
