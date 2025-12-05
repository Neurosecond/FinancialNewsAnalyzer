using System.Data;
using System.Data.Common;

namespace FinancialNewsAnalyzer.src.FinancialNewsAnalyzer.Infrastructure.Persistence;

public class ClickHouseParameter : DbParameter
{
    private string _parameterName = string.Empty;
    private object? _value;
    private DbType _dbType = DbType.String;
    private ParameterDirection _direction = ParameterDirection.Input;
    private bool _isNullable = true;

    public override DbType DbType
    {
        get => _dbType;
        set => _dbType = value;
    }

    public override ParameterDirection Direction
    {
        get => _direction;
        set => _direction = value;
    }

    public override bool IsNullable
    {
        get => _isNullable;
        set => _isNullable = value;
    }

    public override string ParameterName
    {
        get => _parameterName;
        set => _parameterName = value;
    }

    public override int Size { get; set; }

    public override string SourceColumn { get; set; } = string.Empty;

    public override bool SourceColumnNullMapping { get; set; }

    public override object? Value
    {
        get => _value;
        set => _value = value;
    }

    public override void ResetDbType()
    {
        _dbType = DbType.String;
    }

    public override DataRowVersion SourceVersion { get; set; }
}
