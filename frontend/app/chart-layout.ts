// Pure geometry for the week graph, kept apart from React so it can be unit tested.

export type ChartDay = {
  date: string;
  minTemperatureC: number;
  maxTemperatureC: number;
  precipitationMm: number;
};

export type Plot = {
  width: number;
  height: number;
  left: number;
  right: number;
  top: number;
  bottom: number;
};

export type Tick = { value: number; y: number };

export type TemperatureChart = {
  xs: number[];
  maxPoints: string;
  minPoints: string;
  maxYs: number[];
  minYs: number[];
  ticks: Tick[];
};

export type PrecipitationBar = { x: number; y: number; width: number; height: number };

export type PrecipitationChart = {
  bars: PrecipitationBar[];
  ticks: Tick[];
  baselineY: number;
};

// Each day gets an equal column, and its point or bar sits in the middle of it, under the day cards.
export function columnCenters(count: number, plot: Plot): number[] {
  const step = (plot.width - plot.left - plot.right) / count;
  return Array.from({ length: count }, (_, i) => plot.left + step * (i + 0.5));
}

// Picks a step of 1, 2, 5 or 10 times a power of ten that gives about four grid lines. Spans under one
// unit count as one, so a calm week does not get grid lines at hundredths of a degree.
export function niceStep(span: number): number {
  const rough = Math.max(span, 1) / 4;
  const magnitude = 10 ** Math.floor(Math.log10(rough));
  const factor = [1, 2, 5, 10].find((f) => f * magnitude >= rough) ?? 10;
  return factor * magnitude;
}

function ticksBetween(low: number, high: number, step: number): number[] {
  const count = Math.round((high - low) / step);
  // Rounding keeps floating point noise such as 0.30000000000000004 out of the labels.
  return Array.from({ length: count + 1 }, (_, i) => Number((low + step * i).toFixed(6)));
}

export function temperatureChart(days: ChartDay[], plot: Plot): TemperatureChart {
  const xs = columnCenters(days.length, plot);
  const lowest = Math.min(...days.map((d) => d.minTemperatureC));
  const highest = Math.max(...days.map((d) => d.maxTemperatureC));
  const step = niceStep(highest - lowest);
  const low = Math.floor(lowest / step) * step;
  // A flat week still needs a span, or every value would map to the same y and divide by zero.
  const high = Math.max(Math.ceil(highest / step) * step, low + step);
  const scale = (value: number) =>
    plot.top + ((high - value) / (high - low)) * (plot.height - plot.top - plot.bottom);

  const maxYs = days.map((d) => scale(d.maxTemperatureC));
  const minYs = days.map((d) => scale(d.minTemperatureC));
  const points = (ys: number[]) => ys.map((y, i) => `${round(xs[i])},${round(y)}`).join(" ");
  return {
    xs,
    maxPoints: points(maxYs),
    minPoints: points(minYs),
    maxYs,
    minYs,
    ticks: ticksBetween(low, high, step).map((value) => ({ value, y: scale(value) })),
  };
}

export function precipitationChart(days: ChartDay[], plot: Plot, barWidth: number): PrecipitationChart {
  const xs = columnCenters(days.length, plot);
  const highest = Math.max(...days.map((d) => d.precipitationMm));
  // A dry week still gets a 0–1 mm axis, so the empty chart reads as "no rain" instead of breaking.
  const step = niceStep(highest);
  const high = Math.max(Math.ceil(highest / step) * step, 1);
  const baselineY = plot.height - plot.bottom;
  const scale = (value: number) => baselineY - (value / high) * (baselineY - plot.top);

  return {
    bars: days.map((d, i) => {
      const y = scale(d.precipitationMm);
      return { x: xs[i] - barWidth / 2, y, width: barWidth, height: baselineY - y };
    }),
    ticks: ticksBetween(0, high, step).map((value) => ({ value, y: scale(value) })),
    baselineY,
  };
}

function round(value: number): number {
  return Math.round(value * 10) / 10;
}
