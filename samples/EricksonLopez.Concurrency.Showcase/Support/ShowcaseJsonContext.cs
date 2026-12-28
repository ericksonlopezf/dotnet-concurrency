// Copyright © Erickson Lopez. MIT License.
using System.Text.Json.Serialization;
using EricksonLopez.Concurrency.Showcase.Models;

namespace EricksonLopez.Concurrency.Showcase.Support;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = false)]
[JsonSerializable(typeof(BankAccount))]
[JsonSerializable(typeof(ProductInventory))]
[JsonSerializable(typeof(TransferResult))]
public sealed partial class ShowcaseJsonContext : JsonSerializerContext
{
}
