using System.Data;
using Microsoft.Data.SqlClient;

namespace MasterRad.Api.Repositories.SqlServer;

public static class SqlExtensions
{
    /// <summary>
    /// Adds a VARCHAR parameter. The explicit type matters: a default NVARCHAR parameter would force an implicit
    /// conversion of the column. The fixed maximum size keeps one query plan and never truncates the value,
    /// so an overlong key simply finds nothing.
    /// </summary>
    public static void AddVarChar(this SqlParameterCollection parameters, string name, string? value) =>
        parameters.Add(name, SqlDbType.VarChar, 8000).Value = (object?)value ?? DBNull.Value;

    /// <summary>Adds an NVARCHAR parameter, with a fixed size for the same reasons as AddVarChar.</summary>
    public static void AddNVarChar(this SqlParameterCollection parameters, string name, string? value) =>
        parameters.Add(name, SqlDbType.NVarChar, 4000).Value = (object?)value ?? DBNull.Value;

    public static void AddValue(this SqlParameterCollection parameters, string name, SqlDbType type, object? value) =>
        parameters.Add(name, type).Value = value ?? DBNull.Value;

    public static string? GetNullableString(this SqlDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    public static bool IsDuplicateKey(this SqlException exception) => exception.Number is 2627 or 2601;

    /// <summary>Error 547 covers both FOREIGN KEY and CHECK constraints.</summary>
    public static bool IsConstraintViolation(this SqlException exception) => exception.Number == 547;
}
