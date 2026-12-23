"use client";

import { HubConnectionBuilder, HubConnectionState, LogLevel } from "@microsoft/signalr";
import { useEffect, useState } from "react";
import DayHours from "./day-hours";
import ForecastGraph from "./forecast-graph";
import { type Hour } from "./hours";
import PlaceSearch from "./place-search";
import { forecastHubUrl, harestua, type Place } from "./places";
import { describeSymbol } from "./weather-symbols";

// Mirrors GetWeekForecast.Response in the API.
type Day = {
  date: string;
  minTemperatureC: number;
  maxTemperatureC: number;
  precipitationMm: number;
  symbolCode: string | null;
  hours: Hour[];
};

type Forecast = {
  location: string;
  updatedAt: string;
  days: Day[];
};

type ConnectionStatus = "connecting" | "live" | "reconnecting" | "disconnected";

const apiUrl = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5278";

export default function WeekForecast() {
  const [place, setPlace] = useState<Place>(harestua);
  const [forecast, setForecast] = useState<Forecast | null>(null);
  const [status, setStatus] = useState<ConnectionStatus>("connecting");
  const [selectedDate, setSelectedDate] = useState<string | null>(null);

  function selectPlace(selected: Place) {
    // Clear the old place's forecast so it is not shown under the new place's name.
    setForecast(null);
    setSelectedDate(null);
    setStatus("connecting");
    setPlace(selected);
  }

  useEffect(() => {
    // Each connection follows one place, so choosing another place opens a new connection.
    const connection = new HubConnectionBuilder()
      .withUrl(forecastHubUrl(apiUrl, place))
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();
    // Stopping the old place's connection still fires its callbacks; they must not touch the new place's state.
    let current = true;
    const ifCurrent =
      <T extends unknown[]>(update: (...args: T) => void) =>
      (...args: T) => {
        if (current) {
          update(...args);
        }
      };

    // The hub sends the current forecast on connect and pushes a new one whenever it refreshes.
    connection.on("ForecastUpdated", ifCurrent((update: Forecast) => setForecast(update)));
    connection.onreconnecting(ifCurrent(() => setStatus("reconnecting")));
    connection.onreconnected(ifCurrent(() => setStatus("live")));
    connection.onclose(ifCurrent(() => setStatus("disconnected")));

    connection
      .start()
      .then(ifCurrent(() => setStatus("live")))
      .catch(ifCurrent(() => setStatus("disconnected")));

    return () => {
      current = false;
      if (connection.state !== HubConnectionState.Disconnected) {
        void connection.stop();
      }
    };
  }, [place]);

  // A live update that drops the selected day (it has passed) hides the panel by itself.
  const selectedDay = forecast?.days.find((day) => day.date === selectedDate);

  return (
    <section>
      <header className="mb-6 flex flex-wrap items-baseline justify-between gap-2">
        <h1 className="text-3xl font-bold">Værvarsel for {place.name}</h1>
        <StatusBadge status={status} />
      </header>

      <PlaceSearch apiUrl={apiUrl} onSelect={selectPlace} />

      {forecast === null ? (
        <p className="text-slate-600">
          {status === "disconnected" ? "Kunne ikke koble til værtjenesten." : "Henter værvarsel…"}
        </p>
      ) : (
        <>
          <ul className="grid grid-cols-2 gap-4 sm:grid-cols-4 lg:grid-cols-7">
            {forecast.days.map((day) => (
              <DayCard
                key={day.date}
                day={day}
                selected={day.date === selectedDate}
                onSelect={() => setSelectedDate((current) => (current === day.date ? null : day.date))}
              />
            ))}
          </ul>
          {selectedDay !== undefined && <DayHours day={selectedDay} />}
          <ForecastGraph days={forecast.days} />
          <p className="mt-6 text-sm text-slate-500">
            Oppdatert {new Date(forecast.updatedAt).toLocaleString("nb-NO")}. Data fra Meteorologisk institutt.
          </p>
        </>
      )}
    </section>
  );
}

function DayCard({ day, selected, onSelect }: { day: Day; selected: boolean; onSelect: () => void }) {
  // Dates are calendar days in Norway; parse at noon so no time zone shifts them to another day.
  const date = new Date(`${day.date}T12:00:00`);
  return (
    <li>
      <button
        type="button"
        aria-pressed={selected}
        onClick={onSelect}
        className={`h-full w-full cursor-pointer rounded-xl bg-white p-4 text-center shadow-sm hover:bg-sky-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-sky-800 ${selected ? "ring-2 ring-sky-600" : ""}`}
      >
        <span className="block font-semibold">{date.toLocaleDateString("nb-NO", { weekday: "short" })}</span>
        <span className="block text-sm text-slate-500">{date.toLocaleDateString("nb-NO", { day: "numeric", month: "short" })}</span>
        <span className="block my-3 text-sm text-slate-700">{describeSymbol(day.symbolCode)}</span>
        <span className="block text-lg">
          <span className="font-bold text-red-600">{Math.round(day.maxTemperatureC)}°</span>{" "}
          <span className="text-blue-600">{Math.round(day.minTemperatureC)}°</span>
        </span>
        <span className="block mt-1 text-sm text-sky-700">{day.precipitationMm.toFixed(1)} mm</span>
      </button>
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
  const labels: Record<ConnectionStatus, string> = {
    connecting: "kobler til",
    live: "direkte",
    reconnecting: "kobler til på nytt",
    disconnected: "frakoblet",
  };
  return <span className={`rounded-full px-3 py-1 text-sm font-medium ${styles[status]}`}>{labels[status]}</span>;
}
