using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NeivoFlow.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ChangeNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE FUNCTION flow_changed() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                  PERFORM pg_notify('flow_changes', TG_TABLE_NAME);
                  RETURN NULL;
                END;
                $$;
                """);
            foreach (var table in new[] { "Events", "Jobs", "Runs", "Services", "Logs" })
                migrationBuilder.Sql($"CREATE TRIGGER changed AFTER INSERT OR UPDATE ON \"{table}\" FOR EACH STATEMENT EXECUTE FUNCTION flow_changed()");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in new[] { "Events", "Jobs", "Runs", "Services", "Logs" })
                migrationBuilder.Sql($"DROP TRIGGER changed ON \"{table}\"");
            migrationBuilder.Sql("DROP FUNCTION flow_changed()");
        }
    }
}
