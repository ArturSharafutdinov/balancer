using System.Text.Json.Serialization;

namespace Balancer.Core.Rules;

/// <summary>Converts rules to JSON without reflection, which Native AOT does not support.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(RuleSet))]
public sealed partial class RulesJson : JsonSerializerContext;
