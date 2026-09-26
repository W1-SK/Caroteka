using Caroteka.Api.Infrastructure.Configuration;
using Caroteka.Api.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddValidatedOptions();
builder.Services.AddPersistence();
builder.Services.AddControllers();

var app = builder.Build();

app.MapControllers();

app.Run();

public partial class Program;
