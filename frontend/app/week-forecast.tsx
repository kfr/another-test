"use client";

import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr";
import { useEffect, useState } from "react";

// Mirrors GetWeekForecast.Response in the API.
type Day = {
  date: string;
  minTemperatureC: number;
  maxTemperatureC: number;
  precipitationMm: number;
  symbolCode: string | null;
};

type Forecast = {
  location: string;
  updatedAt: string;
  days: Day[];
};

type ConnectionStatus = "connecting" | "live" | "reconnecting" | "disconnected";

const apiUrl = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5278";

export default function WeekForecast() {
  const [forecast, setForecast] = useState<Forecast | null>(null);
  const [status, setStatus] = useState<ConnectionStatus>("connecting");

  useEffect(() => {
    const connection = new HubConnectionBuilder()
      .withUrl(`${apiUrl}/hubs/week-forecast`)
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    // The hub sends the current forecast on connect and pushes a new one whenever it refreshes.
    connection.on("ForecastUpdated", (update: Forecast) => setForecast(update));
    connection.onreconnecting(() => setStatus("reconnecting"));
    connection.onreconnected(() => setStatus("live"));
    connection.onclose(() => setStatus("disconnected"));

    connection
      .start()
      .then(() => setStatus("live"))
      .catch(() => setStatus("disconnected"));

    return () => {
      if (connection.state !== HubConnectionState.Disconnected) {
        void connection.stop();
      }
    };
  }, []);

  return (
    <section>
      <header className="mb-6 flex flex-wrap items-baseline justify-between gap-2">
        <h1 className="text-3xl font-bold">Weather in {forecast?.location ?? "Harestua"}</h1>
        <StatusBadge status={status} />
      </header>

      {forecast === null ? (
        <p className="text-slate-600">
          {status === "disconnected" ? "Could not connect to the forecast service." : "Loading forecast…"}
        </p>
      ) : (
        <>
          <ul className="grid grid-cols-2 gap-4 sm:grid-cols-4 lg:grid-cols-7">
            {forecast.days.map((day) => (
              <DayCard key={day.date} day={day} />
            ))}
          </ul>
          <p className="mt-6 text-sm text-slate-500">
            Updated {new Date(forecast.updatedAt).toLocaleString("nb-NO")}. Data from MET Norway.
          </p>
        </>
      )}
    </section>
  );
}

function DayCard({ day }: { day: Day }) {
  // Dates are calendar days in Norway; parse at noon so no time zone shifts them to another day.
  const date = new Date(`${day.date}T12:00:00`);
  return (
    <li className="rounded-xl bg-white p-4 text-center shadow-sm">
      <p className="font-semibold">{date.toLocaleDateString("en-GB", { weekday: "short" })}</p>
      <p className="text-sm text-slate-500">{date.toLocaleDateString("en-GB", { day: "numeric", month: "short" })}</p>
      <p className="my-3 text-sm text-slate-700">{describe(day.symbolCode)}</p>
      <p className="text-lg">
        <span className="font-bold text-red-600">{Math.round(day.maxTemperatureC)}°</span>{" "}
        <span className="text-blue-600">{Math.round(day.minTemperatureC)}°</span>
      </p>
      <p className="mt-1 text-sm text-sky-700">{day.precipitationMm.toFixed(1)} mm</p>
    </li>
  );
}

function StatusBadge({ status }: { status: ConnectionStatus }) {
  const styles: Record<ConnectionStatus, string> = {
    connecting: "bg-slate-200 text-slate-700",
    live: "bg-green-100 text-green-800",
    reconnecting: "bg-amber-100 text-amber-800",
    disconnected: "bg-red-100 text-red-800",
  };
  return <span className={`rounded-full px-3 py-1 text-sm font-medium ${styles[status]}`}>{status}</span>;
}

// MET Norway symbol codes look like "partlycloudy_day" or "lightsnowshowers_night".
function describe(symbolCode: string | null): string {
  if (symbolCode === null) {
    return "–";
  }
  const name = symbolCode.replace(/_(day|night|polartwilight)$/, "");
  return name.charAt(0).toUpperCase() + name.slice(1);
}
