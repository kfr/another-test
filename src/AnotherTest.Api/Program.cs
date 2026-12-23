using AnotherTest.Api.Features.ChristmasWeather;
using AnotherTest.Api.Features.WeatherForecasts;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddGetChristmasWeather();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

GetWeatherForecast.Map(app);
GetChristmasWeather.Map(app);

app.Run();
