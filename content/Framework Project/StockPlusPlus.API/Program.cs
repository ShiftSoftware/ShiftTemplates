using Microsoft.EntityFrameworkCore;
using StockPlusPlus.Data.DbContext;
using ShiftSoftware.ShiftEntity.Web.Services;
using ShiftSoftware.TypeAuth.AspNetCore.Extensions;
using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Azure;
using ShiftSoftware.ShiftEntity.Core.Attention;
using ShiftSoftware.ShiftEntity.Core.Pii;
using ShiftSoftware.ShiftEntity.Core.Phones;
using ShiftSoftware.ShiftIdentity.Core;
using ShiftSoftware.ShiftEntity.EFCore.Tagging;
using ShiftSoftware.ShiftEntity.Web.Attention;
using ShiftSoftware.ShiftEntity.Web.Tagging;
#if (includeSampleApp)
using StockPlusPlus.API.Endpoints;
using StockPlusPlus.Data.Evaluators;
using StockPlusPlus.Shared.ActionTrees;
using StockPlusPlus.Shared.DTOs.Service;
#endif

#if (internalShiftIdentityHosting)
using ShiftSoftware.ShiftIdentity.AspNetCore.Authentication;
using StockPlusPlus.API.Services;
using ShiftSoftware.ShiftIdentity.Dashboard.AspNetCore.Extentsions;
using ShiftSoftware.ShiftEntity.Model.Replication.IdentityModels;
using ShiftSoftware.ShiftIdentity.Data.Entities;
using ShiftSoftware.ShiftIdentity.Core.Models;
using ShiftSoftware.ShiftEntity.Model.Enums;
using StockPlusPlus.Shared.Localization;
using ShiftSoftware.ShiftIdentity.Dashboard.AspNetCore.Replication;
using ShiftSoftware.ShiftEntity.Model;
using ShiftSoftware.ShiftEntity.Web.Explorer;
using ShiftSoftware.ShiftEntity.Model.Replication;
using Microsoft.AspNetCore.OData;
using ShiftSoftware.TypeAuth.Core;
#endif

#if IDENTITY_DEVELOPMENT_APP
if (!args.Contains("--identity-development", StringComparer.Ordinal))
    throw new InvalidOperationException("This development build requires --identity-development. Rebuild normally for configured application startup.");
await StockPlusPlus.API.Development.IdentityApp.IdentityDevelopmentHost.RunAsync();
return;
#elif IDENTITY_ADMISSION_PREVIEW
if (!args.Contains("--identity-preview", StringComparer.Ordinal))
    throw new InvalidOperationException("This local preview build requires --identity-preview. Rebuild normally to run the application.");
await StockPlusPlus.API.Development.IdentityPreview.IdentityPreviewHost.RunAsync();
return;
#else
#if shiftFrameworkDevelopmentMode
if (args.Contains("--identity-development", StringComparer.Ordinal))
    throw new InvalidOperationException("Build with eng/Start-IdentityDevelopmentApp.ps1 before using --identity-development.");
if (args.Contains("--identity-preview", StringComparer.Ordinal))
    throw new InvalidOperationException("Build the local admission preview with eng/Start-IdentityPreview.ps1 before using --identity-preview.");
#endif

var builder = WebApplication.CreateBuilder(args);

#if shiftFrameworkDevelopmentMode
// Framework development only; a generated project always uses SQL Server. Settings:Database picks the database
// (for example the environment variable Settings__Database=SqliteInMemory):
//   SqlServer (the default) - the SQLServer connection string, temporal tables, migrations and SeedDBAsync below.
//   SqliteInMemory          - a shared SQLite database in memory: it lives as long as the app and starts empty.
//   SqliteFile              - a SQLite file (stockplusplus.db in the working directory): the data survives restarts.
// SQLite is created with EnsureCreated and seeded with SeedShiftIdentitySqliteAsync after the app is built.
var database = builder.Configuration.GetValue<string>("Settings:Database") ?? "SqlServer";
var sqliteConnection = database switch
{
    "SqlServer" => null,
    "SqliteInMemory" => builder.Configuration.GetConnectionString("SqliteInMemory") ?? "Data Source=StockPlusPlus;Mode=Memory;Cache=Shared",
    "SqliteFile" => builder.Configuration.GetConnectionString("SqliteFile") ?? "Data Source=stockplusplus.db",
    _ => throw new InvalidOperationException($"Settings:Database is '{database}'. Use SqlServer, SqliteInMemory or SqliteFile."),
};
#endif

Action<DbContextOptionsBuilder> dbOptionBuilder = x =>
{
#if shiftFrameworkDevelopmentMode
    // SQLite has no temporal tables, so UseTemporal is left out: entity history (revisions) is SQL Server only.
    if (sqliteConnection is not null)
    {
        // SQLite compares text with case; UseCaseInsensitiveText (ShiftEntity) opts in to comparing it without case,
        // as SQL Server does, so a username signs in in any case here too. Leave it out to keep SQLite's default.
        x.UseSqlite(sqliteConnection, sqlite => sqlite.UseCaseInsensitiveText());
        return;
    }
#endif
    x.UseSqlServer(builder.Configuration.GetConnectionString("SQLServer")!)
    .UseTemporal(true);
};

// Also wires attribute-driven endpoints: scans the given (data) assembly for entities decorated with
// [ShiftEntityEndpoint<…>] / [ShiftEntitySecureEndpoint<…>] (e.g. Country) and registers their built-in
// repository + DTO-map entry; the mapping itself comes from the source-generated mapper unless the attribute
// names one. Map the routes below with app.MapShiftEntityEndpoints<DB>().
builder.Services.RegisterShiftRepositories(typeof(StockPlusPlus.Data.Marker).Assembly);
builder.Services.AddShiftEntityPii();
builder.Services.AddShiftPhoneNumbers(o => o.DefaultRegion = "IQ");

builder.Services.AddAttentionEvaluator<IHasDueDate, FrameworkOverdueEvaluator>();
#if (includeSampleApp)
builder.Services.AddAttentionEvaluator<StockPlusPlus.Data.Entities.Invoice, InvoiceMissingReferenceEvaluator>();
// Composition: a second evaluator on Product raises a "Compliance"-scoped signal alongside
// Product's own (default-scope) "ReleasedWithoutPrice" — demonstrates scoped clearing.
builder.Services.AddAttentionEvaluator<StockPlusPlus.Data.Entities.Product, StockPlusPlus.Data.Evaluators.ProductComplianceEvaluator>();
#endif

#if (includeSampleApp)
// The standalone attention endpoints (app.MapAttentionEndpoints<DB>() below) decide access per
// entity type through the ShiftEntityActionMap registry: the same TypeAuth action that secures
// the entity's own endpoints. Signals of a type the registry does not know are denied by
// default, so they are left out of GET api/attention/active. Three surfaces feed the registry:
//   - Attribute endpoints ([ShiftEntitySecureEndpoint<…>], e.g. Country) feed it automatically
//     through RegisterShiftRepositories above.
//   - Minimal API (MapShiftEntitySecureCrud, e.g. Product in MapProductMinimalApi below) feeds
//     it automatically at map time.
//   - Classic controllers (ShiftEntitySecureControllerAsync, e.g. InvoiceController) need this
//     explicit call. The controller receives its action through its constructor, so the
//     framework cannot see the action at startup.
builder.Services.AddShiftEntityAction<StockPlusPlus.Data.Entities.Invoice>(StockPlusPlusActionTree.Invoice);
#endif

#if (includeSampleApp)
// Generic overload also registers StockPlusPlusActionTree with TypeAuth (idempotent — the explicit
// AddActionTree in AddTypeAuth below stays for the other entities; no duplicate).
builder.Services.AddShiftTagging<DB, StockPlusPlusActionTree>(StockPlusPlusActionTree.Tags);
#endif

#if (includeSampleApp)
// Notifications are opt-in. This names the host, its topics, when a topic is raised and the email's footer. The
// subscribers list is a JSON file embedded in the data project, with one section per environment. The sample sender sends
// nothing: it keeps each email in memory. Users and teams need AddIdentityNotificationDirectory, which reads the
// replicated Identity documents, so this sample uses addresses.
builder.Services.AddNotifications<DB>("StockPlusPlus", options =>
{
    options.AddTopics<StockPlusPlus.Data.Notifications.StockPlusPlusTopics>();
    // One line in place of an after-commit handler. A moment only the entity knows, such as "became paid", goes on the
    // entity (IHasNotificationRules), and a rule that needs services goes in a class (options.AddRule).
    options.RaiseWhenCreated<StockPlusPlus.Data.Entities.Invoice>(StockPlusPlus.Data.Notifications.StockPlusPlusTopics.InvoiceCreated);
    options.Email.Footer = "StockPlusPlus sample, Example Street, Example City";
});
builder.Services.AddNotificationSubscribersJson(StockPlusPlus.Data.Notifications.StockPlusPlusTopics.OpenSubscribersFile, builder.Environment.EnvironmentName);
builder.Services.AddSingleton<StockPlusPlus.Data.Notifications.SampleNotificationOutbox>();
builder.Services.AddSingleton<ShiftSoftware.ShiftEntity.Core.Notifications.INotificationEmailSender>(sp => sp.GetRequiredService<StockPlusPlus.Data.Notifications.SampleNotificationOutbox>());
builder.Services.AddScoped<ShiftSoftware.ShiftEntity.Core.Notifications.INotificationEmailContent<StockPlusPlus.Data.Entities.Invoice>, StockPlusPlus.Data.Notifications.InvoiceEmailContent>();

// Save handlers: app code that runs at a stage of every save (before save, after save, before commit, after commit).
// The ones that belong to the data are declared with the context (DB.ConfigureSaveHandlers) and need nothing here.
// This one tells another system about price changes once they are committed. That system is the host's, so the host
// declares the handler. The sample feed tells nobody: it keeps each change in memory.
builder.Services.AddSingleton<StockPlusPlus.Data.SaveHandlers.SamplePriceFeed>();
builder.Services.AddSingleton<StockPlusPlus.Data.SaveHandlers.IPriceFeed>(sp => sp.GetRequiredService<StockPlusPlus.Data.SaveHandlers.SamplePriceFeed>());
builder.Services.AddSaveHandler<StockPlusPlus.Data.SaveHandlers.ProductPriceFeed>();
#endif

// Phase 2 emission: once a save that raised attention signals commits, the framework
// publishes one AttentionRaised event per new signal to the registered consumers (on a
// background drain loop — consumer latency never affects the save). This sample consumer
// just logs each event; a real one would send email / push / audit instead.
builder.Services.AddAttentionConsumer<StockPlusPlus.API.Services.AttentionLoggingConsumer>();

// Phase 2 real-time (Iteration 8, server side): registers SignalR + AttentionRealtimeNotifier,
// which fans each raised signal to the AttentionHub group for its entity type. The matching
// app.MapAttentionHub() below exposes the hub endpoint. The ShiftList / ShiftEntityForm client
// switches that subscribe and react land in Iteration 9.
builder.Services.AddAttentionHub();

// Mapping: every repository's four maps (entity <-> view, entity -> list, entity -> entity) are declared by
// ShiftMapper from the repository's type arguments and the endpoint attributes, in the Data project's build,
// with the framework's conventions — nothing is registered here; RegisterShiftRepositories above registers
// the Data assembly's generated mapper. The sample shows every door:
//   - Country, ProductCategory -> AUTOMATIC: nothing written (CountryRepository, ProductCategoryRepository,
//                                the api/country endpoint)
//   - Invoice, ProductBrand, api/country-generated -> the project's ONE MAPPER CLASS
//                        (Mappers/StockPlusPlusMapper.cs, an ordinary ShiftMapperBase) whose CreateMaps replace
//                        the automatic maps for the pairs it declares; the other pairs stay automatic. A
//                        repository says only how DEEP its maps nest (o.Mapping(m => m.Nested(n))), never
//                        what a member maps from.
//   - Product         -> overrides MapToView/MapToEntity/MapToList in ProductRepository (unchanged door)
//   - api/countrymapped -> a hand-written IShiftEntityMapper (Mappers/CountryMapper.cs) (unchanged door)
// The same maps serve any service that injects Mapper (typed methods) or IMapper. A triple nothing covers
// throws at startup (ShiftEntityMapperValidation) rather than mapping by convention at request time.

builder.Services.AddDbContext<DB>(dbOptionBuilder);
builder.Services.AddHttpClient();

#if (includeSampleApp)
// One explicit host opt-in installs the v2 engine and its seven standard marker dimensions. The Vehicle repository
// replaces the standard single-key Companies dimension with a two-key owner-or-intermediary rule.
builder.Services.AddShiftEntityDataLevelAccess();
#endif

//builder.Services.AddScoped<IFileExplorerAccessControl, FileManagerAccessControl>();

var cosmosConnectionString = builder.Configuration.GetValue<string>("CosmosDb:ConnectionString")!;
if (!string.IsNullOrWhiteSpace(cosmosConnectionString))
    builder.Services.AddSingleton(new CosmosClient(cosmosConnectionString));

var IsCosmosEnabled = builder.Configuration.GetValue<bool>("CosmosDb:Enabled");

builder.Services.AddFileExplorer(x =>
{
    x.UseAzureBlobStorage();

    if (IsCosmosEnabled)
    {
        x.DatabaseId = builder.Configuration.GetValue<string>("CosmosDb:DefaultDatabaseName");
        x.ContainerId = builder.Configuration.GetValue<string>("CosmosDb:FileExplorerContainerId");
    }

});

if (IsCosmosEnabled)
{
#if (internalShiftIdentityHosting)
    builder.Services.AddShiftEntityCosmosDbReplicationOnSave<DB>(x =>
    {
        string databaseId = IdentityDatabaseAndContainerNames.DatabaseName;
        var client = x.Services.GetRequiredService<CosmosClient>();

        // Reusable replication setup. Each SetUpXReplication (+ this aggregate) lives in
        // ShiftIdentity.Dashboard.AspNetCore/Replication and passes no mapping delegates: the documents are mapped
        // through the ShiftMapper mapper AddShiftIdentityDashboard<DB>() (below) registers. Call individual
        // SetUpXReplication<DB>(...) methods to customize.
        x.SetUpAllIdentityReplications<DB>(client, databaseId);
    });

    builder.Services.AddShiftEntityCosmosDbReplication<DB>();
#endif
}

var mvcBuilder = builder.Services
    .AddLocalization()
    .AddControllers();

builder.Services.AddShiftEntityPrint(x =>
{
    x.TokenExpirationInSeconds = 600;
    x.SASTokenKey = "One-Two-Three";
});

mvcBuilder.AddShiftEntityWeb(x =>
{
    x.AddDataAssembly(typeof(StockPlusPlus.Data.Marker).Assembly);
    x.WrapValidationErrorResponseWithShiftEntityResponse(true);

    x.HashId.RegisterHashId(builder.Configuration.GetValue<bool>("Settings:HashIdSettings:AcceptUnencodedIds"));
    x.HashId.RegisterIdentityHashId("one-two", 5);

    var azureStorageAccounts = new List<ShiftSoftware.ShiftEntity.Core.Services.AzureStorageOption>();

    builder.Configuration.Bind("AzureStorageAccounts", azureStorageAccounts);

    x.AddAzureStorage(azureStorageAccounts.ToArray());
#if (internalShiftIdentityHosting)
    // Lets app.MapShiftEntityEndpoints<DB>() (below) discover ShiftIdentity's own attribute-driven CRUD
    // endpoints — the entities carrying [ShiftEntitySecureEndpoint<…>] (Brand, Service, Department).
    // Their DI half is wired inside AddShiftIdentityDashboard.
    x.AddShiftIdentityDataAssembly();
#endif
});

mvcBuilder.AddShiftIdentity(builder.Configuration.GetValue<string>("Settings:TokenSettings:Issuer")!,
    builder.Configuration.GetValue<string>("Settings:TokenSettings:PublicKey")!);

#if (internalShiftIdentityHosting)

// Configure SecurityEmail:Smtp locally (credentials in user secrets). Missing settings fail delivery;
// no message is reported accepted until the SMTP server accepts it.
builder.Services.Configure<SecurityEmailSmtpOptions>(builder.Configuration.GetSection("SecurityEmail:Smtp"));
builder.Services.AddScoped<SmtpSecurityEmailSender>();
builder.Services.AddScoped<ISecurityEmailSender, SendEmailService>();
builder.Services.AddScoped<ISendEmailVerification, SendEmailService>();
builder.Services.AddScoped<ISendEmailResetPassword, SendEmailService>();

mvcBuilder.AddShiftIdentityDashboard<DB>(
    new ShiftIdentityConfiguration
    {
        ShiftIdentityHostingType = ShiftIdentityHostingTypes.Internal,
        Token = new TokenSettingsModel
        {
            ExpireSeconds = builder.Configuration.GetValue<int>("Settings:TokenSettings:TokenExpirySeconds")!,
            Issuer = builder.Configuration.GetValue<string>("Settings:TokenSettings:Issuer")!,
            RSAPrivateKeyBase64 = builder.Configuration.GetValue<string>("Settings:TokenSettings:PrivateKey")!,
        },
        Security = new SecuritySettingsModel
        {
            LoginAttemptsForLockDown = 10,
            LockDownInMinutes = 15,
            RequirePasswordChange = true,
        },
        MfaSettings = new MfaSettingsModel
        {
            Enabled = builder.Configuration.GetValue<bool>("Settings:Mfa:Enabled", true),
            Mandatory = builder.Configuration.GetValue<bool>("Settings:Mfa:Mandatory", false),
            Totp = new TotpSettingsModel { IssuerName = "identity.shift.software" }
        },
        // The identity authority (Settings:Authority): SQL-admitted logins, versioned sessions, protected
        // authenticators and the api/identity/v2 account flows, with the deployed routes keeping their shapes.
        // Settings:FactorProtection holds the keys that protect stored authenticators. The Web client signs in,
        // gets its app codes and renews its session only through the api/identity/v2 addresses, so Authority:Enabled
        // must be true. Requires the identity security tables (the AddIdentitySecurity migration); a host without
        // them stops at startup and says so.
        Authority = builder.Configuration.GetSection("Settings:Authority").Get<AuthoritySettingsModel>() ?? new(),
        FactorProtection = builder.Configuration.GetSection("Settings:FactorProtection").Get<FactorProtectionSettings>() ?? new(),
        FrontEndUrl = builder.Configuration.GetValue<string>("Settings:FrontEndUrl"),
        EmailVerificationRedirectUrl = builder.Configuration.GetValue<string>("Settings:EmailVerificationRedirectUrl"),
        TemporaryTokenSettings = new TemporaryTokenSettingsModel
        {
            Key = builder.Configuration.GetValue<string>("Settings:TokenSettings:TemporaryTokenKey")!,
            Issuer = builder.Configuration.GetValue<string>("Settings:TokenSettings:Issuer")!,
            Audience = "stock-plus-plus",
            ExpireSeconds = 100000,
        },
        RefreshToken = new RefreshTokenSettingsModel
        {
            Audience = "stock-plus-plus",
            ExpireSeconds = 100000,
            Issuer = builder.Configuration.GetValue<string>("Settings:TokenSettings:Issuer")!,
            Key = builder.Configuration.GetValue<string>("Settings:TokenSettings:RefreshTokenKey")!,
        },
        HashIdSettings = new HashIdSettings
        {
            AcceptUnencodedIds = true,
            UserIdsSalt = "k02iUHSb2ier9fiui02349AbfJEI",
            UserIdsMinHashLength = 5
        },
        SASToken = new SASTokenModel
        {
            ExpiresInSeconds = 3600,
            Key = "One-Two-Three-Four-Five",
        },
        ShiftIdentityFeatureLocking = new ShiftIdentityFeatureLocking
        {
            RegionFeatureIsLocked = false,
            CityFeatureIsLocked = false,
            BrandFeatureIsLocked = false,
            DepartmentFeatureIsLocked = false,
            ServiceFeatureIsLocked = false,
            CompanyFeatureIsLocked = false,
            CompanyBranchFeatureIsLocked = false,
            AppFeatureIsLocked = false,
            AccessTreeFeatureIsLocked = false,
            UserFeatureIsLocked = false,
            TeamFeatureIsLocked = false,
        },
        DefaultDataLevelAccessOptions = new ShiftIdentityDefaultDataLevelAccessOptions
        {
            DisableDefaultCountryFilter = true
        }
    }
);
#endif
//mvcBuilder.AddShiftEntityOdata(x =>
//{
//    x.DefaultOptions();
//    x.RegisterAllDTOs(typeof(StockPlusPlus.Shared.Marker).Assembly);
//#if (includeSampleApp)
//    x.OdataEntitySet<ServiceListDTO>("Service");
//#endif
//#if (internalShiftIdentityHosting)
//    x.RegisterShiftIdentityDashboardEntitySets();
//#endif
//});

//builder.Services.AddSwaggerGen(c =>
//{

//});

builder.Services.AddTypeAuth((o) =>
{
    o.AddActionTree<ShiftIdentityActions>();
    o.AddActionTree<ShiftSoftware.ShiftEntity.Core.GeneralActionTree>();
    o.AddActionTree<ShiftSoftware.ShiftEntity.Core.PiiActionTree>();
    o.AddActionTree<ShiftSoftware.ShiftEntity.Core.AzureStorageActionTree>();
#if (includeSampleApp)
    o.AddActionTree<StockPlusPlus.Shared.ActionTrees.StockPlusPlusActionTree>();
#endif
});

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddRazorPages();
}
builder.Services.AddAzureClients(clientBuilder =>
{
    clientBuilder.AddBlobServiceClient(builder.Configuration["devstoreaccount1:blob"]!, preferMsi: true);
    clientBuilder.AddQueueServiceClient(builder.Configuration["devstoreaccount1:queue"]!, preferMsi: true);
});

var app = builder.Build();

//if (builder.Environment.IsDevelopment())
//{
//    var scope = app.Services.CreateScope();

//    var db = scope.ServiceProvider.GetRequiredService<DB>();

//    await db.Database.EnsureCreatedAsync();
//}

if (app.Environment.EnvironmentName != "Test")
{
#if (internalShiftIdentityHosting)
#if shiftFrameworkDevelopmentMode
    if (sqliteConnection is not null)
    {
        // SQLite: the app creates the schema itself (SQL Server migrations are never applied to SQLite), then seeds it.
        await using (var scope = app.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<DB>().Database.EnsureCreatedAsync();

        // The JSON overload: the sample's company, branch, brands and users (SuperUser / OneTwo has full access).
        await app.SeedShiftIdentitySqliteAsync(await File.ReadAllTextAsync(Path.Combine(app.Environment.ContentRootPath, "identity-seed.development.json")));

        // The object overload: rows written in code. A second seed cannot use the first one's keys, so these need none.
        await app.SeedShiftIdentitySqliteAsync(new ShiftSoftware.ShiftIdentity.Data.Seeding.IdentitySeedData
        {
            Departments = [new() { Name = "Sales" }, new() { Name = "After Sales" }],
            Services = [new() { Name = "Repair" }, new() { Name = "Maintenance" }],
        });
    }
    else
    {
#endif
    await app.SeedDBAsync("SuperUser", "OneTwo", new ShiftSoftware.ShiftIdentity.Data.DBSeedOptions
    {
        CountryExternalId = "1",
        CountryShortCode = "IQ",
        CountryCallingCode = "+964",

        RegionExternalId = "1",
        RegionShortCode = "KRG",

        CompanyShortCode = "SFT",
        CompanyExternalId = "-1",
        CompanyAlternativeExternalId = "shift-software",
        CompanyType = CompanyTypes.NotSpecified,

        CompanyBranchExternalId = "-11",
        CompanyBranchShortCode = "SFT-EBL"
    });

    await app.SetFullAccessAsync("t1", "t3");
#if shiftFrameworkDevelopmentMode
    }
#endif
#endif
}

var supportedCultures = new List<CultureInfo>
{
    new("en-US"),
    new("ar-IQ"),
    new("ku-IQ"),
    new("fr-FR"),
};

app.UseRequestLocalization(options =>
{
    options.SetDefaultCulture("en-US");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
    options.RequestCultureProviders = [new AcceptLanguageHeaderRequestCultureProvider()];
    options.ApplyCurrentCultureToResponseHeaders = true;
});

app.MapControllers();
app.MapAttentionEndpoints<DB>();
app.MapAttentionHub();

// Maps the attribute-driven CRUD endpoints (entities decorated with [ShiftEntityEndpoint<…>] /
// [ShiftEntitySecureEndpoint<…>], e.g. Country). DI was wired by RegisterShiftRepositories above; with
// no assemblies passed it discovers them from the registered data assemblies.
app.MapShiftEntityEndpoints<DB>();

#if (internalShiftIdentityHosting)
// ShiftIdentity endpoints are hosted ONLY when this app IS the identity server (internal hosting). Under EXTERNAL
// hosting the app is a microservice that CALLS a separate identity, so it must NOT host login/token/dashboard — it
// only validates tokens (AddShiftIdentity above, which stays unconditional).
//
// One entry point for the whole identity server: MapShiftIdentityDashboard() maps auth
// (login/refresh/MFA/auth-code/external-token, from ShiftIdentity.AspNetCore) AND the dashboard's custom endpoints
// (CompanyCalendar's GetCalendarEvents, User, …). Auth is part of the identity server, not a separate concern.
app.MapShiftIdentityDashboard();
#endif

#if (includeSampleApp)
app.MapShiftTaggingEndpoints<DB>();
#endif

#if (includeSampleApp)
// Minimal-API surface running side-by-side with the controllers, driven by the same
// ShiftEntityCrudHandler — proves the refactor is lossless and demonstrates the
// MapShiftEntitySecureCrud / RequireTypeAuth* extensions end-to-end.
app.MapProductMinimalApi();
app.MapSampleContactMinimalApi();
#endif

app.UseCors(x => x.WithOrigins("*").AllowAnyMethod().AllowAnyHeader());

if (app.Environment.IsDevelopment())
{
    app.UseBlazorFrameworkFiles();
    app.UseStaticFiles();

    //app.UseSwagger();
    //app.UseSwaggerUI();

    app.MapRazorPages();
#if (internalShiftIdentityHosting)
    // Login JS's auth pages at Identity's sign-in addresses (UseLoginJsAuthPages in StockPlusPlus.Web).
    app.MapShiftIdentityAuthPages();
#endif
    app.MapFallbackToFile("index.html");
}

app.Run();
#endif
