using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockPlusPlus.Data.Migrations;

/// <inheritdoc />
public partial class _20261210053351_StaffSessions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "UsedRefreshTokens",
            schema: "ShiftIdentity",
            columns: table => new
            {
                ID = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserID = table.Column<long>(type: "bigint", nullable: false),
                TokenDigest = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                SessionID = table.Column<long>(type: "bigint", nullable: true),
                UsedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UsedRefreshTokens", x => x.ID);
                table.CheckConstraint("CK_UsedRefreshTokens_Digest", "DATALENGTH([TokenDigest]) = 32 AND [ExpiresAt] > [UsedAt]");
                table.ForeignKey(
                    name: "FK_UsedRefreshTokens_Users_UserID",
                    column: x => x.UserID,
                    principalSchema: "ShiftIdentity",
                    principalTable: "Users",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "UserSessions",
            schema: "ShiftIdentity",
            columns: table => new
            {
                ID = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ClientID = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                Audience = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                External = table.Column<bool>(type: "bit", nullable: false),
                AppBinding = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Provider = table.Column<int>(type: "int", nullable: true),
                Tenant = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: true),
                ProviderConfirmed = table.Column<bool>(type: "bit", nullable: false),
                MfaSatisfied = table.Column<bool>(type: "bit", nullable: false),
                FactorGeneration = table.Column<long>(type: "bigint", nullable: false),
                PolicyRevision = table.Column<long>(type: "bigint", nullable: false),
                AuthenticatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LegacyCompatibilityExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                UserAgent = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                CreateDate = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LastSaveDate = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                CreatedByUserID = table.Column<long>(type: "bigint", nullable: true),
                LastSavedByUserID = table.Column<long>(type: "bigint", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                UserID = table.Column<long>(type: "bigint", nullable: false),
                DeviceID = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                RefreshTokenHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: true),
                PreviousRefreshTokenHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: true),
                PreviousRefreshTokenValidUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                AdoptionKey = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: true),
                SignedInAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RotatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LastSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                SecurityVersion = table.Column<long>(type: "bigint", nullable: true),
                RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RevokeReason = table.Column<int>(type: "int", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserSessions", x => x.ID);
                table.CheckConstraint("CK_UserSessions_Context", "[FactorGeneration] >= 1 AND [PolicyRevision] >= 1 AND ([Provider] IS NULL OR [Provider] IN (1, 2)) AND ([Tenant] IS NULL OR [Provider] = 1) AND ([ProviderConfirmed] = 0 OR [Provider] IS NOT NULL)");
                table.CheckConstraint("CK_UserSessions_Session", "([RefreshTokenHash] IS NULL OR DATALENGTH([RefreshTokenHash]) = 32) AND ([PreviousRefreshTokenHash] IS NULL OR DATALENGTH([PreviousRefreshTokenHash]) = 32) AND ([AdoptionKey] IS NULL OR DATALENGTH([AdoptionKey]) = 32) AND (([RevokedAt] IS NULL AND [RevokeReason] IS NULL) OR ([RevokedAt] IS NOT NULL AND [RevokeReason] IS NOT NULL))");
                table.ForeignKey(
                    name: "FK_UserSessions_Users_UserID",
                    column: x => x.UserID,
                    principalSchema: "ShiftIdentity",
                    principalTable: "Users",
                    principalColumn: "ID",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_UsedRefreshTokens_ExpiresAt",
            schema: "ShiftIdentity",
            table: "UsedRefreshTokens",
            column: "ExpiresAt");

        migrationBuilder.CreateIndex(
            name: "IX_UsedRefreshTokens_TokenDigest",
            schema: "ShiftIdentity",
            table: "UsedRefreshTokens",
            column: "TokenDigest",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UsedRefreshTokens_UserID",
            schema: "ShiftIdentity",
            table: "UsedRefreshTokens",
            column: "UserID");

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_PreviousRefreshTokenHash",
            schema: "ShiftIdentity",
            table: "UserSessions",
            column: "PreviousRefreshTokenHash");

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_RefreshTokenHash",
            schema: "ShiftIdentity",
            table: "UserSessions",
            column: "RefreshTokenHash",
            unique: true,
            filter: "[RefreshTokenHash] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_UserID",
            schema: "ShiftIdentity",
            table: "UserSessions",
            column: "UserID");

        migrationBuilder.CreateIndex(
            name: "IX_UserSessions_UserID_AdoptionKey",
            schema: "ShiftIdentity",
            table: "UserSessions",
            columns: new[] { "UserID", "AdoptionKey" },
            unique: true,
            filter: "[AdoptionKey] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "UsedRefreshTokens",
            schema: "ShiftIdentity");

        migrationBuilder.DropTable(
            name: "UserSessions",
            schema: "ShiftIdentity");
    }
}
