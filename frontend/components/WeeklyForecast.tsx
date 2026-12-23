"use client";

import { HubConnectionBuilder, LogLevel } from "@microsoft/signalr";
import { useEffect, useState } from "react";
import {
  type Forecast,
  forecastUnavailable,
  forecastUpdated,
  formatDay,
  hubUrl,
  symbolIcon,
} from "@/lib/forecast";

type Status = "connecting" | "live" | "reconnecting" | "offline";

const statusText: Record<Status, string> = {
  connecting: "Connecting…",
  live: "Live",
  reconnecting: "Reconnecting…",
  offline: "Offline",
};

const statusColor: Record<Status, string> = {
  connecting: "bg-amber-400",
  live: "bg-emerald-500",
  reconnecting: "bg-amber-400",
  offline: "bg-rose-500",
};

export function WeeklyForecast() {
  const [forecast, setForecast] = useState<Forecast | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [status, setStatus] = useState<Status>("connecting");

  useEffect(() => {
    let stopped = false;
    const connection = new HubConnectionBuilder()
      .withUrl(hubUrl)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on(forecastUpdated, (update: Forecast) => {
      setForecast(update);
      setProblem(null);
    });
    connection.on(forecastUnavailable, (message: string) => setProblem(message));
    connection.onreconnecting(() => setStatus("reconnecting"));
    connection.onreconnected(() => setStatus("live"));
    connection.onclose(() => {
      if (!stopped) {
        setStatus("offline");
      }
    });

    // The hub sends the current forecast as soon as the connection is up, so no separate fetch is needed.
    connection
      .start()
      .then(() => setStatus("live"))
      .catch(() => {
        // React's strict mode mounts twice in development, and stopping mid-start rejects start().
        if (!stopped) {
          setStatus("offline");
        }
      });

    return () => {
      stopped = true;
      void connection.stop();
    };
  }, []);

  return (
    <section className="mt-8">
      <div className="flex items-center justify-between text-sm text-slate-600">
        <span className="flex items-center gap-2">
          <span className={`inline-block h-2.5 w-2.5 rounded-full ${statusColor[status]}`} />
          {statusText[status]}
        </span>
        {forecast && (
          <span>Updated {new Date(forecast.updatedAt).toLocaleTimeString("en-GB", { timeStyle: "short" })}</span>
        )}
      </div>

      {problem && (
        <p role="alert" className="mt-4 rounded-lg bg-rose-100 px-4 py-3 text-rose-800">
          {problem}
        </p>
      )}

      {forecast === null ? (
        <p className="mt-8 text-center text-slate-500">Waiting for the forecast…</p>
      ) : (
        <ol className="mt-4 grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          {forecast.days.map((day) => (
            <li key={day.date} className="rounded-xl bg-white p-5 shadow-sm">
              <h2 className="font-semibold">{formatDay(day.date)}</h2>
              <div className="mt-3 text-5xl" title={day.symbolCode ?? undefined} aria-label={day.symbolCode ?? "unknown"}>
                {symbolIcon(day.symbolCode)}
              </div>
              <p className="mt-3 text-2xl font-medium">
                <span className="text-sky-700">{Math.round(day.minTemperatureC)}°</span>
                <span className="text-slate-400"> / </span>
                <span className="text-rose-700">{Math.round(day.maxTemperatureC)}°</span>
              </p>
              <p className="mt-1 text-sm text-slate-600">{day.precipitationMm.toFixed(1)} mm precipitation</p>
            </li>
          ))}
        </ol>
      )}
    </section>
  );
}
