using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.Localization;
using ShiftSoftware.ShiftBlazor.Extensions;
using ShiftSoftware.ShiftBlazor.Services;
using ShiftSoftware.ShiftBlazor.Tagging;
using ShiftSoftware.ShiftIdentity.Blazor.Extensions;
using ShiftSoftware.ShiftIdentity.Blazor.Handlers;
using ShiftSoftware.TypeAuth.Blazor.Extensions;
using StockPlusPlus.Web;
using StockPlusPlus.Shared.Localization;
using System.Globalization;
using ShiftSoftware.ShiftEntity.Core.Extensions;
using ShiftSoftware.ShiftEntity.Core.Pii;
using ShiftSoftware.ShiftEntity.Core.Phones;
#if (internalShiftIdentityHosting)
using ShiftSoftware.ShiftIdentity.Dashboard.Blazor.Extensions;
#endif
#if (includeSampleApp)
using StockPlusPlus.Shared.ActionTrees;
#endif
#if (includeSampleApp && internalShiftIdentityHosting)
using System.Net.Http.Json;
using ShiftSoftware.ShiftEntity.Model.Dtos;
using StockPlusPlus.Shared.DTOs.ProductCategory;
using StockPlusPlus.Shared.DTOs.ProductBrand;
#endif
using ShiftSoftware.ShiftBlazor.Enums;

[assembly: RootNamespace("StockPlusPlus.Web")]
var builder = WebAssemblyHostBuilder.CreateDefault(args);
#if IDENTITY_DEVELOPMENT_APP
if (builder.Configuration.GetValue<bool>("IdentityDevelopment") != true ||
    new Uri(builder.HostEnvironment.BaseAddress).Host != "127.0.0.1")
    throw new InvalidOperationException("This client requires the isolated identity development host.");
var developmentRunID = builder.Configuration["RunID"] ?? throw new InvalidOperationException("Missing owned host identity.");
// The owned host serves only synthetic configuration. Resolve every service address from this origin.
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["BaseURL"] = builder.HostEnvironment.BaseAddress + "api/",
    ["ShiftIdentityApi"] = builder.HostEnvironment.BaseAddress + "api/",
    ["ShiftIdentityFrontEnd"] = builder.HostEnvironment.BaseAddress.TrimEnd('/')
});
#endif
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");


builder.Services.AddScoped(sp =>
{
    var httpClient = new HttpClient(sp.GetRequiredService<TokenMessageHandlerWithAutoRefresh>())
    {
        BaseAddress = new Uri(builder.Configuration!.GetValue<string>("BaseURL")!)
    };

    return httpClient;
});

var baseUrl = builder.Configuration!.GetValue<string>("BaseURL")!;

var shiftIdentityApiURL = builder.Configuration!.GetValue<string>("ShiftIdentityApi")!;
shiftIdentityApiURL = string.IsNullOrWhiteSpace(shiftIdentityApiURL) ? baseUrl : shiftIdentityApiURL; //Fallback to BaseURL if empty

var shiftIdentityFrontEndURL = builder.Configuration!.GetValue<string>("ShiftIdentityFrontEnd")!;
shiftIdentityFrontEndURL = string.IsNullOrWhiteSpace(shiftIdentityFrontEndURL) ? baseUrl : shiftIdentityFrontEndURL; //Fallback to BaseURL if empty

builder.Services.AddShiftBlazor(config =>
{
    config.ShiftConfiguration = options =>
    {
        options.BaseAddress = baseUrl!;
        options.ExternalAddresses = new Dictionary<string, string?>
        {
            ["ShiftIdentityApi"] = shiftIdentityApiURL,
            ["StockPluPlus"] = baseUrl
        };
        options.UserListEndpoint = shiftIdentityApiURL.AddUrlPath("IdentityPublicUser");

        options.AddLanguage("en-US", "English")
               .AddLanguage("fr-FR", "French", LanguageScope.Content)
               .AddLanguage("ar-IQ", "Arabic", true, LanguageScope.UI)
               .AddLanguage("ku-IQ", "Kurdish", true);
#if shiftFrameworkDevelopmentMode

        // Framework development only: StockPlusPlus shows the Compact density, so the team sees the level that will
        // become the default. The template removes this block from new apps. Remove it when Compact becomes the
        // default for every app.
        options.Density = UiDensity.Compact;
#endif
    };

});

builder.Services.AddShiftIdentity("StockPlusPlus-Dev", shiftIdentityApiURL, shiftIdentityFrontEndURL, false);
#if IDENTITY_DEVELOPMENT_APP
StockPlusPlus.Web.Development.IdentityDevelopmentClient.Configure(builder.Services, builder.HostEnvironment.BaseAddress, developmentRunID);
#endif

#if (internalShiftIdentityHosting)
builder.Services.AddShiftIdentityDashboardBlazor(x =>
{
    x.ShiftIdentityHostingType = ShiftSoftware.ShiftIdentity.Core.ShiftIdentityHostingTypes.External;
    x.LogoPath = "/img/shift-full.png";
    x.Title = "StockPlusPlus";
    // Must match the API's Settings:Authority:Enabled: the account screens (password change, authenticator)
    // then run the authority's flows instead of the deployed routes, which refuse them under the authority.
    x.StagedAuthority = builder.Configuration.GetValue<bool>("ShiftIdentityAuthority");
#if IDENTITY_DEVELOPMENT_APP
    x.DynamicTypeAuthActionExpander = () => Task.CompletedTask;
#else
    x.DynamicTypeAuthActionExpander = async () =>
    {
#if (includeSampleApp && !IDENTITY_DEVELOPMENT_APP)
        var httpService = builder.Services.BuildServiceProvider().GetRequiredService<HttpClient>();

        ODataDTO<ProductBrandListDTO>? brands = null!;
        ODataDTO<ProductCategoryListDTO>? categories = null!;

        await Task.WhenAll(new List<Task>
        {
            Task.Run(async () => { brands = await httpService.GetFromJsonAsync<ODataDTO<ProductBrandListDTO>>("ProductBrand"); }),
            Task.Run(async () => { categories = await httpService.GetFromJsonAsync<ODataDTO<ProductCategoryListDTO>>("ProductCategory"); })
        });

        StockPlusPlusActionTree.DataLevelAccess.ProductBrand.Expand(brands!.Value.Select(x => new KeyValuePair<string, string>(x.ID!, x.Name!)).ToList());

        StockPlusPlusActionTree.DataLevelAccess.ProductCategory.Expand(categories!.Value.Select(x => new KeyValuePair<string, string>(x.ID!, x.Name!)).ToList());
#endif
    };
#endif

#if (includeSampleApp)
    x.AddCompanyCustomField("SomeExternalLink", "Some External Link")
    .AddCompanyCustomField("Password", "Password", true)
    .AddCompanyBranchCustomField("Username", "User Name")
    .AddCompanyBranchCustomField("Password", true)
    .AddCompanyBranchPhoneTag("marketing")
    .AddCompanyBranchPhoneTag("customer-service")
    .AddCompanyBranchEmailTag("support")
    .AddCompanyBranchEmailTag("help-desk")
    .AddTeamTag("tag-1")
    .AddTeamTag("tag-2")
    .AddTeamTag("tag-3")
    .AddTeamTag("tag-4");
#endif
});
#endif

builder.Services.AddTypeAuth(x =>
    x
    .AddActionTree<ShiftSoftware.ShiftIdentity.Core.ShiftIdentityActions>()
    .AddActionTree<ShiftSoftware.ShiftEntity.Core.GeneralActionTree>()
    .AddActionTree<ShiftSoftware.ShiftEntity.Core.PiiActionTree>()
    .AddActionTree<ShiftSoftware.ShiftEntity.Core.AzureStorageActionTree>()
#if (includeSampleApp)
    .AddActionTree<StockPlusPlusActionTree>()
#endif
);

builder.Services.AddShiftEntityPii();
builder.Services.AddShiftPhoneNumbers(o => o.DefaultRegion = "IQ");

#if (includeSampleApp)
// Shared config for the tag components (ShiftTagList / ShiftTagForm / ShiftTagPicker).
// The pages that host them are app-owned: Pages/Tags/TagList.razor (/tags) and
// Pages/Tags/TagForm.razor (/tags/{Key?}).
// Generic overload also registers StockPlusPlusActionTree with client-side TypeAuth (idempotent —
// the explicit AddActionTree in AddTypeAuth below stays for the other entities; no duplicate).
builder.Services.AddShiftBlazorTagging<StockPlusPlusActionTree>(o =>
{
    o.BaseUrlKey = "StockPluPlus";
    o.TypeAuthAction = StockPlusPlusActionTree.Tags;
});
#endif

var host = builder.Build();

var setMan = host.Services.GetRequiredService<SettingManager>();

var culture = setMan.GetCulture();

CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

#if IDENTITY_DEVELOPMENT_APP
await host.Services.GetRequiredService<ShiftSoftware.ShiftIdentity.Blazor.IdentitySession>().RenewAsync();
#else
await host.RefreshTokenAsync(50);
#endif

await host.RunAsync();
