using AnotherTest.Api.Common;
using AnotherTest.Api.Features.ChristmasWeather;
using AnotherTest.Api.Features.Places;
using AnotherTest.Api.Features.WeatherForecasts;
using AnotherTest.Api.Features.WeekForecast;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddFrontendCors(builder.Configuration);
builder.Services.AddGetChristmasWeather();
builder.Services.AddGetWeekForecast(builder.Configuration);
builder.Services.AddSearchPlaces();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseCors(FrontendCors.PolicyName);

GetWeatherForecast.Map(app);
GetChristmasWeather.Map(app);
GetWeekForecast.Map(app);
SearchPlaces.Map(app);

app.Run();
