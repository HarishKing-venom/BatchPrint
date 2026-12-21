using BatchPrint.Web.Clients;
using BatchPrint.Web.Controllers;
using BatchPrint.Web.Options;
using BatchPrint.Web.Repositories;
using BatchPrint.Web.Services;
using BatchPrint.Web.Worker;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Settings, validated at startup.
builder.Services.AddOptions<BatchPrintOptions>().BindConfiguration(BatchPrintOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<LabelPrintApiOptions>().BindConfiguration(LabelPrintApiOptions.Section).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddOptions<UiOptions>().BindConfiguration(UiOptions.Section).ValidateDataAnnotations()
    .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.TimeZone, out _), "Ui:TimeZone is not a known time zone.")
    .ValidateOnStart();

// Repositories (stateless).
builder.Services.AddSingleton<SqlConnectionFactory>();
builder.Services.AddSingleton<SourceDataRepository>();
builder.Services.AddSingleton<LabelPrintRunRepository>();
builder.Services.AddSingleton<LabelPrintItemRepository>();
builder.Services.AddSingleton<LabelPrintJobRepository>();

// The open run in memory, and the worker.
builder.Services.AddSingleton<ActiveRunState>();
builder.Services.AddSingleton<PrintWorkerWakeUp>();
builder.Services.AddScoped<PrintRunProcessor>();
builder.Services.AddHostedService<PrintRunBackgroundService>();

builder.Services.AddHttpClient<ILabelPrintApiClient, LabelPrintApiClient>((services, http) =>
{
    var api = services.GetRequiredService<IOptionsMonitor<LabelPrintApiOptions>>().CurrentValue;
    http.BaseAddress = new Uri(api.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(api.TimeoutSeconds);
});

// Services used by the controller.
builder.Services.AddScoped<LabelPrintRunCreationService>();
builder.Services.AddScoped<LabelPrintRunCommandService>();
builder.Services.AddScoped<ReprintService>();
builder.Services.AddScoped<LabelPrintRunQueryService>();

builder.Services.AddControllersWithViews(mvc =>
{
    mvc.Filters.Add<EnsureActiveRunLoadedFilter>();
    mvc.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler(error => error.Run(context => context.Response.WriteAsync("Something went wrong. The details are in the app log.")));

app.UseStaticFiles();
app.MapControllers();

app.Run();
