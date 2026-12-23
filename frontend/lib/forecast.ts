// Mirrors GetWeeklyForecast.Response in AnotherTest.Api.
export type Day = {
  date: string;
  minTemperatureC: number;
  maxTemperatureC: number;
  precipitationMm: number;
  symbolCode: string | null;
};

export type Forecast = {
  location: string;
  updatedAt: string;
  days: Day[];
};

export const apiUrl = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5278";
export const hubUrl = `${apiUrl}/hubs/weekly-forecast`;

// Message names sent by the hub.
export const forecastUpdated = "ForecastUpdated";
export const forecastUnavailable = "ForecastUnavailable";

// MET symbol codes combine words, e.g. "lightrainshowers_day" or "heavysnowandthunder".
// The first matching word wins, so the more specific ones come first.
const icons: [word: string, icon: string][] = [
  ["thunder", "⛈️"],
  ["sleet", "🌨️"],
  ["snow", "❄️"],
  ["rain", "🌧️"],
  ["fog", "🌫️"],
  ["partlycloudy", "⛅"],
  ["cloudy", "☁️"],
  ["fair", "🌤️"],
  ["clearsky", "☀️"],
];

export function symbolIcon(symbolCode: string | null): string {
  const match = symbolCode === null ? undefined : icons.find(([word]) => symbolCode.includes(word));
  return match?.[1] ?? "❔";
}

export function formatDay(date: string): string {
  // Dates are calendar days in Norway; parse at noon UTC so no time zone shifts the day.
  return new Date(`${date}T12:00:00Z`).toLocaleDateString("en-GB", {
    weekday: "long",
    day: "numeric",
    month: "short",
    timeZone: "UTC",
  });
}
