"use client";

import { type FormEvent, useState } from "react";
import { describePlace, type Place, placesSearchUrl } from "./places";

type SearchState =
  | { kind: "idle" }
  | { kind: "searching" }
  | { kind: "found"; places: Place[] }
  | { kind: "failed" };

export default function PlaceSearch({ apiUrl, onSelect }: { apiUrl: string; onSelect: (place: Place) => void }) {
  const [query, setQuery] = useState("");
  const [search, setSearch] = useState<SearchState>({ kind: "idle" });

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (query.trim() === "") {
      return;
    }

    setSearch({ kind: "searching" });
    try {
      const response = await fetch(placesSearchUrl(apiUrl, query));
      if (!response.ok) {
        setSearch({ kind: "failed" });
        return;
      }
      const result: { places: Place[] } = await response.json();
      setSearch({ kind: "found", places: result.places });
    } catch {
      setSearch({ kind: "failed" });
    }
  }

  function select(place: Place) {
    setQuery("");
    setSearch({ kind: "idle" });
    onSelect(place);
  }

  return (
    <div className="mb-6">
      <form role="search" onSubmit={submit} className="flex gap-2">
        <label htmlFor="place-search" className="sr-only">
          Søk etter sted
        </label>
        <input
          id="place-search"
          type="search"
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          placeholder="Søk etter sted, for eksempel Bergen"
          maxLength={100}
          className="flex-1 rounded-lg border border-slate-300 bg-white px-3 py-2"
        />
        <button
          type="submit"
          disabled={search.kind === "searching"}
          className="rounded-lg bg-sky-700 px-4 py-2 font-medium text-white disabled:opacity-50"
        >
          Søk
        </button>
      </form>

      {search.kind === "searching" && <p className="mt-2 text-sm text-slate-600">Søker…</p>}
      {search.kind === "failed" && <p className="mt-2 text-sm text-red-700">Kunne ikke søke etter steder.</p>}
      {search.kind === "found" && search.places.length === 0 && (
        <p className="mt-2 text-sm text-slate-600">Fant ingen steder med det navnet.</p>
      )}
      {search.kind === "found" && search.places.length > 0 && (
        <ul className="mt-2 divide-y divide-slate-100 rounded-lg bg-white shadow-sm">
          {search.places.map((place) => (
            <li key={`${place.latitude},${place.longitude}`}>
              <button
                type="button"
                onClick={() => select(place)}
                className="w-full px-3 py-2 text-left hover:bg-slate-50"
              >
                {describePlace(place)}
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
