using System.Text.Json.Serialization;
using MenuLab.Api.Endpoints;
using MenuLab.Api.Infrastructure;
using MenuLab.Governance;
using MenuLab.Identity;
using MenuLab.SharedKernel.Auditing;
using MenuLab.SharedKernel.Observability;
using MenuLab.Tenancy;

var builder = WebApplication.CreateBuilder(args);

builder.AddMenuLabObservability();

builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddMenuLabHealthChecks();
builder.Services.AddMenuLabAntiforgery();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActor, HttpCurrentActor>();
builder.Services.AddScoped<GuestAccess>();

builder.Services.AddTenancyModule();
builder.Services.AddGovernanceModule();
builder.Services.AddIdentityModule(builder.Configuration);

var app = builder.Build();

app.DeployDatabaseIfConfigured();

app.UseMenuLabTelemetryEnrichment();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseApiAntiforgery();
app.UseAuthorization();

app.MapMenuLabHealthChecks();
app.MapAntiforgeryToken();
app.MapStaffAuthEndpoints();
app.MapStaffTwoFactorEndpoints();
app.MapExternalLoginEndpoints();
app.MapStaffPasskeyEndpoints();
app.MapGuestAuthEndpoints();
app.MapPlatformEndpoints();
app.MapGuestEndpoints();
app.MapInvitationAcceptanceEndpoints();
app.MapSignupEndpoints();
app.MapOrganizationGroup()
    .MapOrganizationStructureEndpoints()
    .MapStaffManagementEndpoints()
    .MapCapabilityEndpoints();

app.Run();

/// <summary>Entry point marker for WebApplicationFactory in integration tests.</summary>
public partial class Program;
