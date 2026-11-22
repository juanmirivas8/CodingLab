CREATE TABLE [tenancy].[Tables]
(
    [Id]             UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId] UNIQUEIDENTIFIER NOT NULL,
    [LocationId]     UNIQUEIDENTIFIER NOT NULL,
    [Label]          NVARCHAR(50)     NOT NULL, -- unique within the Location, e.g. "12" or "Terrace 3"
    [CreatedAt]      DATETIMEOFFSET   NOT NULL,
    CONSTRAINT [PK_Tables] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_Tables_LocationId_Label] UNIQUE ([LocationId], [Label]),
    CONSTRAINT [FK_Tables_Locations] FOREIGN KEY ([LocationId], [OrganizationId]) REFERENCES [tenancy].[Locations] ([Id], [OrganizationId])
);
GO
