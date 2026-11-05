using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LearnAble.BE.Repositories.Migrations;

public partial class SplitStaffAndSystemAdmin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint("ck_app_user_super_admin_role", "app_user");
        migrationBuilder.Sql(RemapRoles(down: false));
        migrationBuilder.DropColumn("is_super_admin", "app_user");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>("is_super_admin", "app_user", type: "boolean", nullable: false, defaultValue: false);
        migrationBuilder.Sql(RemapRoles(down: true));
        migrationBuilder.AddCheckConstraint("ck_app_user_super_admin_role", "app_user", "NOT is_super_admin OR role = 'Admin'");
    }

    private static string RemapRoles(bool down)
    {
        var sourceRole = down ? "Staff" : "Admin";
        var destinationRole = down ? "Admin" : "Staff";
        var eligibility = down ? "u.role = 'Staff'" : "u.role = 'Admin' AND NOT u.is_super_admin";
        var restoreFlags = down ? "UPDATE app_user SET is_super_admin = (role = 'Admin');" : "";

        // Role participates in an alternate key referenced by four composite foreign keys.
        // Recreate the original constraints inside the same migration transaction after
        // changing both sides. Never delete/reinsert users or overwrite their credentials.
        return $"""
            DO $migration$
            DECLARE fk record;
            BEGIN
                CREATE TEMP TABLE learnable_role_foreign_keys ON COMMIT DROP AS
                SELECT conrelid::regclass AS table_name, conname AS constraint_name,
                       pg_get_constraintdef(oid) AS definition
                FROM pg_constraint
                WHERE contype = 'f' AND confrelid = 'app_user'::regclass
                  AND confkey @> ARRAY[(SELECT attnum FROM pg_attribute
                      WHERE attrelid = 'app_user'::regclass AND attname = 'role')]::smallint[];

                FOR fk IN SELECT * FROM learnable_role_foreign_keys LOOP
                    EXECUTE format('ALTER TABLE %s DROP CONSTRAINT %I', fk.table_name, fk.constraint_name);
                END LOOP;

                {restoreFlags}
                UPDATE question q SET creator_role = '{destinationRole}' FROM app_user u
                    WHERE q.created_by = u.user_id AND q.creator_role = '{sourceRole}' AND {eligibility};
                UPDATE learning_material m SET uploader_role = '{destinationRole}' FROM app_user u
                    WHERE m.uploaded_by = u.user_id AND m.uploader_role = '{sourceRole}' AND {eligibility};
                UPDATE student_profile p SET user_role = '{destinationRole}' FROM app_user u
                    WHERE p.user_id = u.user_id AND p.user_role = '{sourceRole}' AND {eligibility};
                UPDATE lecturer_profile p SET user_role = '{destinationRole}' FROM app_user u
                    WHERE p.user_id = u.user_id AND p.user_role = '{sourceRole}' AND {eligibility};
                UPDATE app_user u SET role = '{destinationRole}' WHERE {eligibility};

                FOR fk IN SELECT * FROM learnable_role_foreign_keys LOOP
                    EXECUTE format('ALTER TABLE %s ADD CONSTRAINT %I %s', fk.table_name, fk.constraint_name, fk.definition);
                END LOOP;
                DROP TABLE learnable_role_foreign_keys;
            END $migration$;
            """;
    }
}
