-- Idempotent SQL script to configure Role ('Admin' | 'User') on dbo.AdminUsers
-- Only username = 'admin' gets Role = 'Admin'; all other existing accounts get Role = 'User'.
IF COL_LENGTH('dbo.AdminUsers', 'Role') IS NULL
BEGIN
    ALTER TABLE [dbo].[AdminUsers]
        ADD [Role] NVARCHAR(20) NOT NULL
            CONSTRAINT [DF_AdminUsers_Role] DEFAULT N'User';
END
GO

-- Drop old check constraint if present
IF EXISTS (
    SELECT 1
    FROM sys.check_constraints
    WHERE name = N'CK_AdminUsers_Role'
      AND parent_object_id = OBJECT_ID(N'dbo.AdminUsers')
)
BEGIN
    ALTER TABLE [dbo].[AdminUsers] DROP CONSTRAINT [CK_AdminUsers_Role];
END
GO

-- Ensure only username = 'admin' has Role = 'Admin', and everyone else has Role = 'User'
UPDATE [dbo].[AdminUsers]
SET [Role] = CASE
    WHEN LOWER(LTRIM(RTRIM([Username]))) = N'admin' THEN N'Admin'
    ELSE N'User'
END;
GO

ALTER TABLE [dbo].[AdminUsers]
    ADD CONSTRAINT [CK_AdminUsers_Role]
    CHECK ([Role] IN (N'Admin', N'User'));
GO
