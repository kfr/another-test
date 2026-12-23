// Pure helpers for a day's hour-by-hour forecast, kept apart from React so they can be unit tested.

// Mirrors GetWeekForecast.Hour in the API.
export type Hour = {
  time: string;
  temperatureC: number;
  precipitationMm: number;
  periodHours: number;
  windSpeedMps: number;
  windFromDirectionDegrees: number;
  symbolCode: string | null;
};

const twoDigits = (value: number) => value.toString().padStart(2, "0");

// The time already carries Norwegian local time, so read the hour from the string:
// going through Date would shift it into the browser's time zone.
function startHour(hour: Hour): number {
  return Number(hour.time.slice(11, 13));
}

export function timeLabel(hour: Hour): string {
  const start = startHour(hour);
  if (hour.periodHours <= 1) {
    return twoDigits(start);
  }
  return `${twoDigits(start)}–${twoDigits(start + hour.periodHours)}`;
}

const compassPoints = ["N", "NØ", "Ø", "SØ", "S", "SV", "V", "NV"];

// 45° sectors centred on each point, so north covers 337.5° up to (not including) 22.5°.
export function compassDirection(degrees: number): string {
  const normalized = ((degrees % 360) + 360) % 360;
  return compassPoints[Math.floor((normalized + 22.5) / 45) % compassPoints.length];
}

export function windLabel(hour: Hour): string {
  return `${Math.round(hour.windSpeedMps)} m/s fra ${compassDirection(hour.windFromDirectionDegrees)}`;
}
