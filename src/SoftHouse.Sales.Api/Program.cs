using JasperFx;
using SoftHouse.Hosting;
using SoftHouse.Sales;

var builder = WebApplication.CreateBuilder(args);

builder.AddSoftHouseHosting(
    new SoftHouseHostOptions
    {
        ServiceName = "sales-api",
        ConfigureMarten = SalesModule.ConfigureMarten,
        ConfigureWolverine = SalesModule.ConfigureWolverine,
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
