using MenuLab.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace MenuLab.IntegrationTests;

/// <summary>
/// Guards the hand-written EF Core mappings against the SQL project (D2): every table and column mapped by a module
/// DbContext must exist in the deployed dacpac schema with the same type and nullability.
/// </summary>
public class SchemaDriftTests(TestEnvironment database)
{
    public static TheoryData<string> ModuleContexts()
    {
        var data = new TheoryData<string>();
        foreach (var type in ModuleContextTypes())
            data.Add(type.FullName!);
        return data;
    }

    private static IEnumerable<Type> ModuleContextTypes() =>
        new[] { "MenuLab.Tenancy", "MenuLab.Identity", "MenuLab.Governance" }
            .Select(System.Reflection.Assembly.Load)
            .SelectMany(a => a.GetTypes())
            .Where(t => typeof(DbContext).IsAssignableFrom(t) && !t.IsAbstract)
            .OrderBy(t => t.FullName);

    [Fact]
    public void Every_module_has_at_least_one_DbContext()
    {
        Assert.NotEmpty(ModuleContextTypes());
    }

    [Theory]
    [MemberData(nameof(ModuleContexts))]
    public async Task Mapped_tables_and_columns_exist_in_the_database(string contextTypeName)
    {
        await using var factory = new MenuLabApiFactory(database);
        using var scope = factory.Services.CreateScope();
        var contextType = ModuleContextTypes().Single(t => t.FullName == contextTypeName);
        var context = (DbContext)scope.ServiceProvider.GetRequiredService(contextType);

        var actual = await LoadColumnsAsync();
        var problems = new List<string>();

        foreach (var expected in ExpectedColumns(context.Model))
        {
            if (!actual.TryGetValue((expected.Schema, expected.Table, expected.Column), out var column))
            {
                problems.Add($"{expected.Schema}.{expected.Table}.{expected.Column}: missing in database");
                continue;
            }
            if (!SameType(expected.StoreType, column))
                problems.Add($"{expected.Schema}.{expected.Table}.{expected.Column}: EF type {expected.StoreType}, database {column.Describe()}");
            if (expected.Nullable != column.Nullable)
                problems.Add($"{expected.Schema}.{expected.Table}.{expected.Column}: EF nullable={expected.Nullable}, database nullable={column.Nullable}");
        }

        Assert.True(problems.Count == 0, $"{contextType.Name} drifts from MenuLab.Database:\n" + string.Join('\n', problems));
    }

    private sealed record ExpectedColumn(string Schema, string Table, string Column, string StoreType, bool Nullable);

    private static IEnumerable<ExpectedColumn> ExpectedColumns(IModel model)
    {
        foreach (var entityType in model.GetEntityTypes())
        {
            if (entityType.IsMappedToJson())
                continue; // stored inside its owner's JSON container column, checked below

            var table = entityType.GetTableName();
            if (table is null)
                continue;
            var schema = entityType.GetSchema() ?? "dbo";
            var store = StoreObjectIdentifier.Table(table, schema);

            foreach (var property in entityType.GetFlattenedProperties())
            {
                var column = property.GetColumnName(store);
                if (column is null)
                    continue;
                yield return new(schema, table, column, property.GetColumnType(store), property.IsColumnNullable(store));
            }

            foreach (var navigation in entityType.GetNavigations().Where(n => n.TargetEntityType.IsMappedToJson() && n.TargetEntityType.IsOwned()))
            {
                var container = navigation.TargetEntityType.GetContainerColumnName();
                if (container is not null)
                    yield return new(schema, table, container, "nvarchar(max)", !navigation.ForeignKey.IsRequiredDependent);
            }

            foreach (var complex in entityType.GetComplexProperties().Where(c => c.ComplexType.GetContainerColumnName() is not null))
                yield return new(schema, table, complex.ComplexType.GetContainerColumnName()!, "nvarchar(max)", complex.IsNullable);
        }
    }

    private sealed record DbColumn(string DataType, int? MaxLength, int? Precision, int? Scale, int? DateTimePrecision, bool Nullable)
    {
        public string Describe() => $"{DataType}(len={MaxLength}, p={Precision}, s={Scale}, dtp={DateTimePrecision})";
    }

    private async Task<Dictionary<(string, string, string), DbColumn>> LoadColumnsAsync()
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand("""
            SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, NUMERIC_PRECISION, NUMERIC_SCALE, DATETIME_PRECISION, IS_NULLABLE
            FROM INFORMATION_SCHEMA.COLUMNS
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var columns = new Dictionary<(string, string, string), DbColumn>(StringTupleComparer.Instance);
        while (await reader.ReadAsync())
        {
            columns[(reader.GetString(0), reader.GetString(1), reader.GetString(2))] = new(
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetInt32(4),
                reader.IsDBNull(5) ? null : reader.GetByte(5),
                reader.IsDBNull(6) ? null : reader.GetInt32(6),
                reader.IsDBNull(7) ? null : (int)reader.GetInt16(7),
                reader.GetString(8) == "YES");
        }
        return columns;
    }

    /// <summary>Compares an EF store type such as <c>nvarchar(256)</c>, <c>decimal(18,2)</c> or <c>datetimeoffset</c> with INFORMATION_SCHEMA data.</summary>
    private static bool SameType(string efType, DbColumn column)
    {
        var open = efType.IndexOf('(');
        var baseType = (open < 0 ? efType : efType[..open]).Trim().ToLowerInvariant();
        if (baseType != column.DataType.ToLowerInvariant())
            return false;
        if (open < 0)
            return true;

        var args = efType[(open + 1)..efType.IndexOf(')')].Split(',', StringSplitOptions.TrimEntries);
        return baseType switch
        {
            "nvarchar" or "varchar" or "nchar" or "char" or "varbinary" or "binary" =>
                (args[0].Equals("max", StringComparison.OrdinalIgnoreCase) ? -1 : int.Parse(args[0])) == column.MaxLength,
            "decimal" or "numeric" => int.Parse(args[0]) == column.Precision && (args.Length < 2 || int.Parse(args[1]) == column.Scale),
            "datetime2" or "datetimeoffset" or "time" => int.Parse(args[0]) == column.DateTimePrecision,
            _ => true,
        };
    }

    private sealed class StringTupleComparer : IEqualityComparer<(string, string, string)>
    {
        public static readonly StringTupleComparer Instance = new();
        private static readonly StringComparer C = StringComparer.OrdinalIgnoreCase;
        public bool Equals((string, string, string) x, (string, string, string) y) => C.Equals(x.Item1, y.Item1) && C.Equals(x.Item2, y.Item2) && C.Equals(x.Item3, y.Item3);
        public int GetHashCode((string, string, string) o) => HashCode.Combine(C.GetHashCode(o.Item1), C.GetHashCode(o.Item2), C.GetHashCode(o.Item3));
    }
}
