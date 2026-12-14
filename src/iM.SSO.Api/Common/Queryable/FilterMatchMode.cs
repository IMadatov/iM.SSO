using System.Text.Json;
using System.Text.Json.Serialization;

namespace iM.SSO.Api.Common.Queryable;

[JsonConverter(typeof(CamelCaseJsonStringEnumConverter))]
public enum FilterMatchMode
{
    Equals,
    NotEquals,
    Contains,
    StartsWith,
    EndsWith,
    Gt,
    Gte,
    Lt,
    Lte,
    IsNull,
    IsNotNull,
}

internal sealed class CamelCaseJsonStringEnumConverter()
    : JsonStringEnumConverter(JsonNamingPolicy.CamelCase);
