using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations
{
    /// <inheritdoc />
    public partial class AddLearningAssistant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "assistant_conversation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UniversityId = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActiveMaterialId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActiveSlideNumber = table.Column<int>(type: "integer", nullable: true),
                    Language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Revision = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assistant_conversation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_assistant_conversation_learning_material_ActiveMaterialId",
                        column: x => x.ActiveMaterialId,
                        principalTable: "learning_material",
                        principalColumn: "material_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_assistant_conversation_student_profile_StudentId",
                        column: x => x.StudentId,
                        principalTable: "student_profile",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assistant_conversation_subject_SubjectId",
                        column: x => x.SubjectId,
                        principalTable: "subject",
                        principalColumn: "subject_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assistant_conversation_university_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "knowledge_chunk",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UniversityId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    MaterialId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentVersion = table.Column<Guid>(type: "uuid", nullable: false),
                    Content = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    PageNumber = table.Column<int>(type: "integer", nullable: true),
                    SlideNumber = table.Column<int>(type: "integer", nullable: true),
                    Section = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    EmbeddingModel = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Embedding = table.Column<float[]>(type: "real[]", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_knowledge_chunk", x => x.Id);
                    table.CheckConstraint("ck_chunk_page", "\"PageNumber\" IS NULL OR \"PageNumber\" > 0");
                    table.CheckConstraint("ck_chunk_slide", "\"SlideNumber\" IS NULL OR \"SlideNumber\" > 0");
                    table.ForeignKey(
                        name: "FK_knowledge_chunk_learning_material_MaterialId",
                        column: x => x.MaterialId,
                        principalTable: "learning_material",
                        principalColumn: "material_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_knowledge_chunk_subject_SubjectId",
                        column: x => x.SubjectId,
                        principalTable: "subject",
                        principalColumn: "subject_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_knowledge_chunk_university_UniversityId",
                        column: x => x.UniversityId,
                        principalTable: "university",
                        principalColumn: "university_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "assistant_message",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Content = table.Column<string>(type: "character varying(32000)", maxLength: 32000, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    EvidenceStatus = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    SearchMode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    UsedWebSearch = table.Column<bool>(type: "boolean", nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    InputTokens = table.Column<int>(type: "integer", nullable: false),
                    OutputTokens = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assistant_message", x => x.Id);
                    table.ForeignKey(
                        name: "FK_assistant_message_assistant_conversation_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "assistant_conversation",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "assistant_citation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    SourceType = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    MaterialId = table.Column<Guid>(type: "uuid", nullable: true),
                    ChunkId = table.Column<Guid>(type: "uuid", nullable: true),
                    DocumentVersion = table.Column<Guid>(type: "uuid", nullable: true),
                    PageNumber = table.Column<int>(type: "integer", nullable: true),
                    SlideNumber = table.Column<int>(type: "integer", nullable: true),
                    Url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    RetrievedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assistant_citation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_assistant_citation_assistant_message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "assistant_message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "assistant_tool_invocation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToolName = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    LatencyMs = table.Column<long>(type: "bigint", nullable: false),
                    Success = table.Column<bool>(type: "boolean", nullable: false),
                    ResultCount = table.Column<int>(type: "integer", nullable: false),
                    SanitizedErrorCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assistant_tool_invocation", x => x.Id);
                    table.ForeignKey(
                        name: "FK_assistant_tool_invocation_assistant_message_MessageId",
                        column: x => x.MessageId,
                        principalTable: "assistant_message",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_assistant_citation_MessageId_SourceId",
                table: "assistant_citation",
                columns: new[] { "MessageId", "SourceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_assistant_conversation_ActiveMaterialId",
                table: "assistant_conversation",
                column: "ActiveMaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_assistant_conversation_CreatedAt",
                table: "assistant_conversation",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_assistant_conversation_DeletedAt",
                table: "assistant_conversation",
                column: "DeletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_assistant_conversation_StudentId",
                table: "assistant_conversation",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_assistant_conversation_SubjectId",
                table: "assistant_conversation",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_assistant_conversation_UniversityId_StudentId_SubjectId_Upd~",
                table: "assistant_conversation",
                columns: new[] { "UniversityId", "StudentId", "SubjectId", "UpdatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_assistant_message_ConversationId_CreatedAt_Id",
                table: "assistant_message",
                columns: new[] { "ConversationId", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_assistant_tool_invocation_MessageId",
                table: "assistant_tool_invocation",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_knowledge_chunk_MaterialId",
                table: "knowledge_chunk",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_knowledge_chunk_SubjectId",
                table: "knowledge_chunk",
                column: "SubjectId");

            migrationBuilder.CreateIndex(
                name: "IX_knowledge_chunk_UniversityId_SubjectId_MaterialId_IsPublish~",
                table: "knowledge_chunk",
                columns: new[] { "UniversityId", "SubjectId", "MaterialId", "IsPublished", "DocumentVersion" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "assistant_citation");

            migrationBuilder.DropTable(
                name: "assistant_tool_invocation");

            migrationBuilder.DropTable(
                name: "knowledge_chunk");

            migrationBuilder.DropTable(
                name: "assistant_message");

            migrationBuilder.DropTable(
                name: "assistant_conversation");
        }
    }
}
