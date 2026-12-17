using JasperFx;
using SoftHouse.Delivery;
using SoftHouse.Hosting;
using SoftHouse.Timesheets;

var builder = WebApplication.CreateBuilder(args);

builder.AddSoftHouseHosting(
    new SoftHouseHostOptions
    {
        ServiceName = "operations-api",
        ConfigureMarten = store =>
        {
            DeliveryModule.ConfigureMarten(store);
            TimesheetsModule.ConfigureMarten(store);
        },
        ConfigureWolverine = wolverine =>
        {
            DeliveryModule.ConfigureWolverine(wolverine);
            TimesheetsModule.ConfigureWolverine(wolverine);
        },
    }
);

builder.Services.AddOpenApi();

var app = builder.Build();

app.UseSoftHouseHosting();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("docker"))
{
    // The document is read by Scalar in the gateway, without a token.
    app.MapOpenApi().AllowAnonymous();
}

// JasperFx commands: `codegen write` in the image build, `resources setup`, `describe`; plain run otherwise.
return await app.RunJasperFxCommands(args);

public partial class Program;
