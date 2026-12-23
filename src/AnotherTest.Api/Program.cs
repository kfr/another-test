using AnotherTest.Api.Common;
using AnotherTest.Api.Features.ChristmasWeather;
using AnotherTest.Api.Features.WeatherForecasts;
using AnotherTest.Api.Features.WeeklyForecast;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddFrontendCors();
builder.Services.AddGetChristmasWeather();
builder.Services.AddGetWeeklyForecast();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseCors();

GetWeatherForecast.Map(app);
GetChristmasWeather.Map(app);
GetWeeklyForecast.Map(app);

app.Run();
