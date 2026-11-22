CREATE TABLE [tenancy].[Locations]
(
    [Id]                 UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId]     UNIQUEIDENTIFIER NOT NULL,
    [BrandId]            UNIQUEIDENTIFIER NOT NULL,
    [Name]               NVARCHAR(200)    NOT NULL,
    [Type]               NVARCHAR(20)     NOT NULL,
    [Slug]               NVARCHAR(80)     NOT NULL, -- public, URL-safe, unique across the platform
    [IsActive]           BIT              NOT NULL,
    [DefaultLanguage]    NVARCHAR(35)     NOT NULL,
    [SupportedLanguages] NVARCHAR(MAX)    NOT NULL,
    [Currency]           NVARCHAR(3)      NOT NULL,
    [TimeZone]           NVARCHAR(64)     NOT NULL,
    [TaxDisplayMode]     NVARCHAR(20)     NOT NULL,
    [CreatedAt]          DATETIMEOFFSET   NOT NULL,
    CONSTRAINT [PK_Locations] PRIMARY KEY ([Id]),
    CONSTRAINT [UQ_Locations_Id_OrganizationId] UNIQUE ([Id], [OrganizationId]),
    CONSTRAINT [UQ_Locations_Slug] UNIQUE ([Slug]),
    -- Composite FK: a Location's Brand must belong to the same Organization.
    CONSTRAINT [FK_Locations_Brands] FOREIGN KEY ([BrandId], [OrganizationId]) REFERENCES [tenancy].[Brands] ([Id], [OrganizationId]),
    CONSTRAINT [CK_Locations_Type] CHECK ([Type] IN (N'Restaurant', N'Bar', N'Cafe', N'FoodTruck', N'Kiosk', N'Other')),
    CONSTRAINT [CK_Locations_TaxDisplayMode] CHECK ([TaxDisplayMode] IN (N'TaxInclusive', N'TaxExclusive'))
);
GO
CREATE INDEX [IX_Locations_OrganizationId_BrandId] ON [tenancy].[Locations] ([OrganizationId], [BrandId]);
GO
