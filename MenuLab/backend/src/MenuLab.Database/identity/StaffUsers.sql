-- ASP.NET Core Identity user store (schema version 3) for staff accounts.
CREATE TABLE [identity].[StaffUsers]
(
    [Id]                   UNIQUEIDENTIFIER NOT NULL,
    [CreatedAt]            DATETIMEOFFSET   NOT NULL,
    [UserName]             NVARCHAR(256)    NULL,
    [NormalizedUserName]   NVARCHAR(256)    NULL,
    [Email]                NVARCHAR(256)    NULL,
    [NormalizedEmail]      NVARCHAR(256)    NULL,
    [EmailConfirmed]       BIT              NOT NULL,
    [PasswordHash]         NVARCHAR(MAX)    NULL,
    [SecurityStamp]        NVARCHAR(MAX)    NULL,
    [ConcurrencyStamp]     NVARCHAR(MAX)    NULL,
    [PhoneNumber]          NVARCHAR(256)    NULL,
    [PhoneNumberConfirmed] BIT              NOT NULL,
    [TwoFactorEnabled]     BIT              NOT NULL,
    [LockoutEnd]           DATETIMEOFFSET   NULL,
    [LockoutEnabled]       BIT              NOT NULL,
    [AccessFailedCount]    INT              NOT NULL,
    CONSTRAINT [PK_StaffUsers] PRIMARY KEY ([Id])
);
GO
CREATE INDEX [IX_StaffUsers_NormalizedEmail] ON [identity].[StaffUsers] ([NormalizedEmail]);
GO
CREATE UNIQUE INDEX [UX_StaffUsers_NormalizedUserName] ON [identity].[StaffUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
GO
