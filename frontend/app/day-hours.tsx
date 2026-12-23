import { timeLabel, windLabel, type Hour } from "./hours";
import { describeSymbol } from "./weather-symbols";

type Day = {
  date: string;
  hours: Hour[];
};

export default function DayHours({ day }: { day: Day }) {
  // Dates are calendar days in Norway; parse at noon so no time zone shifts them to another day.
  const date = new Date(`${day.date}T12:00:00`);
  const heading = date.toLocaleDateString("nb-NO", { weekday: "long", day: "numeric", month: "long", year: "numeric" });
  return (
    <section aria-label={`Time for time ${heading}`} className="mt-6 rounded-xl bg-white p-4 shadow-sm">
      <h2 className="mb-3 text-xl font-semibold first-letter:uppercase">{heading}</h2>
      <div className="overflow-x-auto">
        <table className="w-full text-left text-sm">
          <thead className="text-slate-500">
            <tr>
              <th scope="col" className="py-2 pr-4 font-medium">Tid</th>
              <th scope="col" className="py-2 pr-4 font-medium">Vær</th>
              <th scope="col" className="py-2 pr-4 text-right font-medium">Temperatur</th>
              <th scope="col" className="py-2 pr-4 text-right font-medium">Nedbør</th>
              <th scope="col" className="py-2 font-medium">Vind</th>
            </tr>
          </thead>
          <tbody>
            {day.hours.map((hour) => (
              <tr key={hour.time} className="border-t border-slate-100">
                <th scope="row" className="whitespace-nowrap py-2 pr-4 font-semibold">{timeLabel(hour)}</th>
                <td className="whitespace-nowrap py-2 pr-4 text-slate-700">{describeSymbol(hour.symbolCode)}</td>
                <td className="whitespace-nowrap py-2 pr-4 text-right">{Math.round(hour.temperatureC)}°</td>
                <td className="whitespace-nowrap py-2 pr-4 text-right text-sky-700">{hour.precipitationMm.toFixed(1)} mm</td>
                <td className="whitespace-nowrap py-2">
                  <span className="inline-flex items-center gap-2">
                    <WindArrow fromDegrees={hour.windFromDirectionDegrees} />
                    {windLabel(hour)}
                  </span>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  );
}

// The direction is where the wind comes from; turn the arrow half a circle so it points the way the wind blows.
function WindArrow({ fromDegrees }: { fromDegrees: number }) {
  return (
    <svg
      aria-hidden="true"
      viewBox="0 0 16 16"
      className="h-4 w-4 text-slate-600"
      style={{ transform: `rotate(${fromDegrees + 180}deg)` }}
    >
      <path d="M8 1 L12 9 H9 V15 H7 V9 H4 Z" fill="currentColor" />
    </svg>
  );
}
