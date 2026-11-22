-- The tenant. Not tenant-filtered itself: its Id is the OrganizationId of every tenant-owned row.
CREATE TABLE [tenancy].[Organizations]
(
    [Id]              UNIQUEIDENTIFIER NOT NULL,
    [Name]            NVARCHAR(200)    NOT NULL,
    [CreatedAt]       DATETIMEOFFSET   NOT NULL,
    -- Set when the Org Owner has verified their email; guests can reach Locations only afterwards.
    [OwnerVerifiedAt] DATETIMEOFFSET   NULL,
    -- Non-null while suspended by a Platform Admin (who and when).
    [SuspendedAt]     DATETIMEOFFSET   NULL,
    [SuspendedBy]     UNIQUEIDENTIFIER NULL,
    [ReinstatedAt]    DATETIMEOFFSET   NULL,
    [ReinstatedBy]    UNIQUEIDENTIFIER NULL,
    CONSTRAINT [PK_Organizations] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Organizations_Suspension] CHECK (([SuspendedAt] IS NULL AND [SuspendedBy] IS NULL) OR ([SuspendedAt] IS NOT NULL AND [SuspendedBy] IS NOT NULL))
);
GO
