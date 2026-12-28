// Copyright © Erickson Lopez. MIT License.
using System.Data;
using System.Diagnostics.CodeAnalysis;

namespace EricksonLopez.Concurrency.Dapper.Tests;

/// <summary>
/// Minimal <see cref="IDbDataParameter"/> test double for Dapper type handler verification.
/// </summary>
public sealed class StubDbDataParameter : IDbDataParameter
{
    private string _parameterName = string.Empty;
    private string _sourceColumn = string.Empty;

    public DbType DbType { get; set; }

    public ParameterDirection Direction { get; set; }

    public bool IsNullable => true;

    [AllowNull]
    public string ParameterName
    {
        get => _parameterName;
        set => _parameterName = value ?? string.Empty;
    }

    [AllowNull]
    public string SourceColumn
    {
        get => _sourceColumn;
        set => _sourceColumn = value ?? string.Empty;
    }

    public DataRowVersion SourceVersion { get; set; }

    public object? Value { get; set; }

    public byte Precision { get; set; }

    public byte Scale { get; set; }

    public int Size { get; set; }
}
