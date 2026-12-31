using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SuperAbp.Exam.Migrations
{
    /// <inheritdoc />
    public partial class AddQuestionBankIdToKnowledgePoint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "QuestionBankId",
                table: "AppKnowledgePoints",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_AppKnowledgePoints_QuestionBankId_ParentId",
                table: "AppKnowledgePoints",
                columns: new[] { "QuestionBankId", "ParentId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppKnowledgePoints_QuestionBankId_ParentId",
                table: "AppKnowledgePoints");

            migrationBuilder.DropColumn(
                name: "QuestionBankId",
                table: "AppKnowledgePoints");
        }
    }
}
