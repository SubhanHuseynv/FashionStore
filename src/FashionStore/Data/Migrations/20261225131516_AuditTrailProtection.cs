using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FashionStore.Data.Migrations
{
    /// <summary>Status tarixçəsi və audit jurnalına yalnız sətir əlavə etmək olar; bunu tətbiq yox, bazanın özü qoruyur.</summary>
    public partial class AuditTrailProtection : Migration
    {
        private static readonly string[] Tables = { "OrderStatusHistory", "AuditLogs" };

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE FUNCTION fs_reject_audit_change() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'Table % is append-only: % is not allowed', TG_TABLE_NAME, TG_OP;
END;
$$;");
            foreach (var table in Tables)
            {
                migrationBuilder.Sql($@"
CREATE TRIGGER ""TR_{table}_AppendOnly"" BEFORE UPDATE OR DELETE OR TRUNCATE ON ""{table}""
FOR EACH STATEMENT EXECUTE FUNCTION fs_reject_audit_change();");
            }
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in Tables)
            {
                migrationBuilder.Sql($@"DROP TRIGGER ""TR_{table}_AppendOnly"" ON ""{table}"";");
            }
            migrationBuilder.Sql("DROP FUNCTION fs_reject_audit_change();");
        }
    }
}
