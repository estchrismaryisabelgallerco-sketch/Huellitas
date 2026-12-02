
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Huellitas.Migrations
{
    /// <inheritdoc />
    public partial class AgregarVeterinarioResponsableConsulta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Crear la columna temporalmente como nullable.
            migrationBuilder.AddColumn<int>(
                name: "PersonalId",
                table: "Consultas",
                type: "int",
                nullable: true);

            // 2. Recuperar el veterinario responsable desde la cita
            // asociada a cada consulta existente.
            migrationBuilder.Sql(
                @"UPDATE `Consultas` AS co
                  INNER JOIN `Citas` AS ci
                      ON ci.`Id` = co.`CitaId`
                  SET co.`PersonalId` = ci.`PersonalId`
                  WHERE co.`PersonalId` IS NULL;");

            // 3. Convertir la columna en obligatoria.
            // Si alguna consulta no recibió un PersonalId válido,
            // la operación fallará en lugar de asignar un responsable ficticio.
            migrationBuilder.AlterColumn<int>(
                name: "PersonalId",
                table: "Consultas",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            // 4. Crear el índice.
            migrationBuilder.CreateIndex(
                name: "IX_Consultas_PersonalId",
                table: "Consultas",
                column: "PersonalId");

            // 5. Crear la relación con Personal.
            migrationBuilder.AddForeignKey(
                name: "FK_Consultas_Personal_PersonalId",
                table: "Consultas",
                column: "PersonalId",
                principalTable: "Personal",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Consultas_Personal_PersonalId",
                table: "Consultas");

            migrationBuilder.DropIndex(
                name: "IX_Consultas_PersonalId",
                table: "Consultas");

            migrationBuilder.DropColumn(
                name: "PersonalId",
                table: "Consultas");
        }
    }
}