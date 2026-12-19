using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Web.Migrations
{
    /// <inheritdoc />
    public partial class AddUserIsDeleted : Migration
    {
        /// <summary>
        /// The built-in administrator. Kept as a literal here because migrations must
        /// stay valid independently of application code.
        /// </summary>
        private const string DefaultAdminId = "fd02cef4-d6af-429b-92b4-8c95ca0bb07e";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "Users",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            // Back-fill. Before this migration the ONLY code path that could set
            // Active = 0 was UserService.DeleteUser, so every inactive row is in
            // fact a soft-deleted row. Active is left unchanged, as required.
            migrationBuilder.Sql($@"
                UPDATE Users
                   SET IsDeleted = 1
                 WHERE Active = 0
                   AND Id <> '{DefaultAdminId}';");

            // Repair the default administrator if a previous API call removed it.
            migrationBuilder.Sql($@"
                UPDATE Users
                   SET Active = 1,
                       IsDeleted = 0
                 WHERE Id = '{DefaultAdminId}';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Collapse back to the previous single-flag model so the migration
            // is reversible without losing which users had been deleted.
            migrationBuilder.Sql(@"
                UPDATE Users
                   SET Active = 0
                 WHERE IsDeleted = 1;");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "Users");
        }
    }
}
