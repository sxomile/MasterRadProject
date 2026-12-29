using System.Data.SqlTypes;

namespace MasterRad.Api.Infrastructure;

/// <summary>
/// Brings values to the precision of their SQL Server columns before they reach either database.
/// MongoDB's date and decimal types are more precise, so the same input would otherwise be read back differently.
/// </summary>
public static class ColumnPrecision
{
    /// <summary>DATETIME: steps of 1/300 of a second, without a time zone.</summary>
    public static DateTime? ToDateTimeColumn(DateTime? value)
    {
        if (value is not { } dateTime)
        {
            return null;
        }

        var withoutZone = dateTime.Kind == DateTimeKind.Unspecified ? dateTime : dateTime.ToUniversalTime();
        return DateTime.SpecifyKind(new SqlDateTime(withoutZone).Value, DateTimeKind.Unspecified);
    }

    /// <summary>DECIMAL(10,2): two decimals.</summary>
    public static decimal? ToDecimalColumn(decimal? value) =>
        value is { } number ? SqlDecimal.ConvertToPrecScale(new SqlDecimal(number), 10, 2).Value : null;

    /// <summary>MONEY: four decimals.</summary>
    public static decimal? ToMoneyColumn(decimal? value) =>
        value is { } amount ? new SqlMoney(amount).ToDecimal() : null;
}
