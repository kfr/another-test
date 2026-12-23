import { columnCenters, precipitationChart, temperatureChart, type ChartDay, type Plot } from "./chart-layout";

// Matches the 7-column card grid above, so each day's point sits roughly under its card on wide screens.
const plot: Plot = { width: 700, height: 200, left: 36, right: 8, top: 12, bottom: 28 };
const barWidth = 24;

// Temperature and precipitation have different units, so they get a chart each instead of two y-axes.
export default function ForecastGraph({ days }: { days: ChartDay[] }) {
  if (days.length === 0) {
    return null;
  }
  return (
    <section aria-label="Graf for uken" className="mt-6 grid gap-4 rounded-xl bg-white p-4 shadow-sm">
      <TemperatureGraph days={days} />
      <PrecipitationGraph days={days} />
    </section>
  );
}

function TemperatureGraph({ days }: { days: ChartDay[] }) {
  const chart = temperatureChart(days, plot);
  return (
    <figure>
      <figcaption className="mb-2 flex flex-wrap items-center justify-between gap-2">
        <span className="font-semibold">Temperatur (°C)</span>
        <span className="flex gap-4 text-sm text-slate-600">
          <LegendLine className="stroke-red-600" label="Høyeste" />
          <LegendLine className="stroke-blue-600" label="Laveste" />
        </span>
      </figcaption>
      <svg viewBox={`0 0 ${plot.width} ${plot.height}`} className="w-full" role="img" aria-label="Høyeste og laveste temperatur per dag">
        <Grid ticks={chart.ticks} unit="°" />
        <polyline points={chart.maxPoints} fill="none" strokeWidth={2} className="stroke-red-600" />
        <polyline points={chart.minPoints} fill="none" strokeWidth={2} className="stroke-blue-600" />
        {chart.xs.map((x, i) => (
          <g key={days[i].date}>
            <circle cx={x} cy={chart.maxYs[i]} r={4} strokeWidth={2} className="fill-red-600 stroke-white" />
            <circle cx={x} cy={chart.minYs[i]} r={4} strokeWidth={2} className="fill-blue-600 stroke-white" />
          </g>
        ))}
        <DayAxis days={days} />
        <HoverColumns days={days} describe={(d) => `høyeste ${Math.round(d.maxTemperatureC)}°, laveste ${Math.round(d.minTemperatureC)}°`} />
      </svg>
    </figure>
  );
}

function PrecipitationGraph({ days }: { days: ChartDay[] }) {
  const chart = precipitationChart(days, plot, barWidth);
  return (
    <figure>
      <figcaption className="mb-2 font-semibold">Nedbør (mm)</figcaption>
      <svg viewBox={`0 0 ${plot.width} ${plot.height}`} className="w-full" role="img" aria-label="Nedbør per dag">
        <Grid ticks={chart.ticks} unit="" />
        {chart.bars.map((bar, i) =>
          bar.height > 0 ? <path key={days[i].date} d={roundedTopBar(bar)} className="fill-sky-600" /> : null,
        )}
        <DayAxis days={days} />
        <HoverColumns days={days} describe={(d) => `${d.precipitationMm.toFixed(1)} mm`} />
      </svg>
    </figure>
  );
}

function Grid({ ticks, unit }: { ticks: { value: number; y: number }[]; unit: string }) {
  return (
    <g>
      {ticks.map((tick) => (
        <g key={tick.value}>
          <line x1={plot.left} x2={plot.width - plot.right} y1={tick.y} y2={tick.y} strokeWidth={1} className="stroke-slate-200" />
          <text x={plot.left - 6} y={tick.y} textAnchor="end" dominantBaseline="middle" className="fill-slate-500 text-xs">
            {tick.value.toLocaleString("nb-NO")}
            {unit}
          </text>
        </g>
      ))}
    </g>
  );
}

function DayAxis({ days }: { days: ChartDay[] }) {
  const xs = columnCenters(days.length, plot);
  return (
    <g>
      {days.map((day, i) => (
        <text key={day.date} x={xs[i]} y={plot.height - 8} textAnchor="middle" className="fill-slate-600 text-xs">
          {weekday(day)}
        </text>
      ))}
    </g>
  );
}

// A full-height transparent column per day is a far easier hover target than a 4px point or a thin bar.
function HoverColumns({ days, describe }: { days: ChartDay[]; describe: (day: ChartDay) => string }) {
  const xs = columnCenters(days.length, plot);
  const step = (plot.width - plot.left - plot.right) / days.length;
  return (
    <g>
      {days.map((day, i) => (
        <rect key={day.date} x={xs[i] - step / 2} y={0} width={step} height={plot.height} fill="transparent" className="hover:fill-slate-900/5">
          <title>{`${dateLabel(day)}: ${describe(day)}`}</title>
        </rect>
      ))}
    </g>
  );
}

function LegendLine({ className, label }: { className: string; label: string }) {
  return (
    <span className="flex items-center gap-1">
      <svg width="16" height="8" aria-hidden="true">
        <line x1="0" x2="16" y1="4" y2="4" strokeWidth={2} className={className} />
      </svg>
      {label}
    </span>
  );
}

// Only the top corners are rounded; the bar stays square where it meets the baseline.
function roundedTopBar({ x, y, width, height }: { x: number; y: number; width: number; height: number }): string {
  const r = Math.min(4, height, width / 2);
  return `M${x},${y + height} V${y + r} Q${x},${y} ${x + r},${y} H${x + width - r} Q${x + width},${y} ${x + width},${y + r} V${y + height} Z`;
}

// Dates are calendar days in Norway; parse at noon so no time zone shifts them to another day.
const toDate = (day: ChartDay) => new Date(`${day.date}T12:00:00`);
const weekday = (day: ChartDay) => toDate(day).toLocaleDateString("nb-NO", { weekday: "short" });
const dateLabel = (day: ChartDay) => toDate(day).toLocaleDateString("nb-NO", { weekday: "long", day: "numeric", month: "long" });
