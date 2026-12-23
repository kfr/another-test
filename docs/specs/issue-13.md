# Spec: Trykk på en dag og se temperatur, nedbør og vind time for time

Spec for #13, written by Software Factory for task `01a2a4cc-f354-7e9b-ba45-bf5fdcbbf754`.

## Problem

The front page shows seven day cards and two week graphs (temperature and precipitation) for the chosen place. A day card only gives the day's lowest and highest temperature, its total precipitation and one weather symbol. The issue (in Norwegian: «Trykk på en dag og se temperatur, nedbør og vind time for time») asks that the user can **tap a day and see temperature, precipitation and wind hour by hour** for that day.

Today the API throws the hourly data away: `GetWeekForecast.Summarize` reduces MET Norway's time series to one `Day` per calendar day, and it does not read wind at all.

## What changes

- **API (`Features/WeekForecast/GetWeekForecast.cs`)**: every `Day` in the week forecast also carries the day's forecast steps (`Hours`): time, temperature, precipitation for the step's period, wind speed, wind direction and weather symbol. The data reaches the frontend the way the rest of the forecast does, through the `/week-forecast` endpoint and the `ForecastUpdated` SignalR message, so the hourly view also updates live.
- **Frontend (`frontend/app/`)**: the day cards become buttons. Tapping one selects that day and shows an hourly panel below the cards with one row per step: time, symbol, temperature, precipitation and wind (speed and direction). Tapping the selected day again closes the panel.

## What does not change

- No new endpoint, slice, hub or hub message. The week summary values (`MinTemperatureC`, `MaxTemperatureC`, `PrecipitationMm`, `SymbolCode`) and how they are computed stay the same.
- The week graphs (`forecast-graph.tsx`, `chart-layout.ts`) stay as they are.
- Wind gusts are not shown: MET Norway's `compact` format, which the slice uses, has no gusts. Switching to the `complete` format is out of scope.
- Place search and the connection handling in `week-forecast.tsx` stay as they are.

## Design

### Why extend the week forecast instead of adding a day endpoint

The hourly data comes from the very same MET Norway response the week forecast already fetches every refresh. Adding it to `Day` means one request to MET per place, no second slice that copies the MET client code, and the hourly panel updates together with the cards. The cost is a larger message: the compact series has about 85 steps over the week (hourly for roughly the first 2–3 days, six-hourly after that), which is a few kB of JSON — acceptable.

### API

New nested records in `GetWeekForecast`:

```csharp
public record Hour(
    DateTimeOffset Time,            // start of the step, in Norwegian time (offset +01:00/+02:00)
    double TemperatureC,            // instant.details.air_temperature
    double PrecipitationMm,         // from next_1_hours, else next_6_hours, else 0
    int PeriodHours,                // 1 or 6: which period PrecipitationMm and SymbolCode cover
    double WindSpeedMps,            // instant.details.wind_speed
    double WindFromDirectionDegrees,// instant.details.wind_from_direction (0 = from north, 90 = from east)
    string? SymbolCode);            // summary of the same period as PrecipitationMm

public record Day(
    DateOnly Date,
    double MinTemperatureC,
    double MaxTemperatureC,
    double PrecipitationMm,
    string? SymbolCode,
    IReadOnlyList<Hour> Hours);     // ordered by Time
```

Rules:

- A step belongs to the Norwegian calendar day of its start time, the same grouping `Summarize` already uses, so the hours of a day always explain its summary.
- Prefer `next_1_hours` over `next_6_hours`, for both precipitation and symbol, the same way the daily precipitation already does. `PeriodHours` says which one was used (`1` or `6`). A step with neither (the last step of the series) gets `PrecipitationMm` 0, `PeriodHours` 1 and `SymbolCode` null.
- `PrecipitationMm` is rounded to one decimal.
- `Time` is sent with the Norwegian offset (convert with the existing `ToNorway`), so the frontend can show the local hour without knowing about time zones.
- Read `wind_speed` and `wind_from_direction` into the private `InstantDetails` record. They are always in MET's compact response. If they are missing, System.Text.Json gives 0, which is acceptable here.

Later days only have six-hourly steps (00, 06, 12, 18). The issue says "time for time", but MET has no hourly data that far ahead. These steps are shown as six-hour intervals, not filled in or interpolated.

### Frontend

- `week-forecast.tsx`: add `Hour` to the `Day` type that mirrors the API. Add a `selectedDate: string | null` state. `DayCard` renders its content inside a `<button>` with `aria-pressed`, and the selected card gets a visible highlight (for example a ring). Clicking a card toggles `selectedDate`. Selecting another place resets it to `null`. If a forecast update no longer contains the selected date (the day has passed), no panel is shown.
- New `frontend/app/day-hours.tsx`: the panel for the selected day. A heading with the full date (e.g. «onsdag 23. desember»), then a table with the columns *Tid*, *Vær*, *Temperatur*, *Nedbør*, *Vind*. On narrow screens the table scrolls sideways (`overflow-x-auto`) rather than wrapping. The symbol uses the existing `describeSymbol`. Wind shows as e.g. «4 m/s fra SV» with a small arrow rotated to point the way the wind blows (`wind_from_direction + 180`).
- New `frontend/app/hours.ts` with pure, unit-tested helpers, kept apart from React like `chart-layout.ts`:
  - `timeLabel(hour)`: `"14"` for a one-hour step, `"12–18"` for a six-hour step. Read the hour straight from the ISO string, since `Time` already carries the Norwegian offset. Formatting through the browser's time zone would shift it for users outside Norway.
  - `compassDirection(degrees)`: one of the eight Norwegian points `N, NØ, Ø, SØ, S, SV, V, NV`, where 337.5–22.5 is `N` and 360 counts as `N`.
  - `windLabel(hour)`: `"4 m/s fra SV"`, with the speed rounded to whole m/s.
- The UI text is Norwegian (bokmål), like the rest of the page.

## Testing

- **API** (`tests/AnotherTest.Api.Tests/Features/WeekForecast/GetWeekForecastTests.cs`): add `wind_speed`/`wind_from_direction` to the fixture's `instant.details` and assert the `Hours` of the days. Cover the preference for the one-hour period, six-hour steps with `PeriodHours` 6, the last step without any period, grouping by Norwegian day (the `2026-12-23T23:00:00Z` step belongs to the 24th) and the Norwegian offset on `Time`. The test's `Day` record compares with `Assert.Equal`. A record holding an array or list compares that member by reference, so either compare `Hours` separately or keep the existing summary assertions on a projection without `Hours`. Existing tests must keep passing.
- **Frontend** (`frontend/app/hours.test.ts`, `npm test`): `timeLabel` for 1- and 6-hour steps, including a time with a `+02:00` offset; `compassDirection` at 0, 22.4, 22.5, 180, 359 and 360; `windLabel` rounding.
- **Manual**: run the API and `npm run dev`. Tap today: hourly rows appear. Tap a day five days ahead: six-hour rows appear. Tap again: the panel closes. Choose another place: the panel closes.
- The repository checks: `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes`.

## Open questions

- **A table or a graph?** The spec uses a table, which shows all three measurements, including wind direction, without new chart code. An hourly graph like the week graphs could come later.
- **Six-hour steps for later days**: the spec shows them as intervals. The alternative is to make only the days with hourly data tappable. Please confirm.
- **Gusts**: they are left out (see above). If they are wanted, that is a separate change to the `complete` format.

## Proposed tasks

Each task becomes its own implementation issue once the spec is approved.

### 1. API: add hourly steps (temperature, precipitation, wind, symbol) to each day of the week forecast

Part of the spec "Trykk på en dag og se temperatur, nedbør og vind time for time" (issue #13). This task does the API part. The frontend task builds on it.

## Goal

Add the day's forecast steps to each `Day` in the week forecast, with temperature, precipitation, wind and symbol, so the frontend can show a day hour by hour. The data goes out through the existing `/week-forecast` endpoint and the `ForecastUpdated` hub message. Add no new endpoint or slice.

## Changes

`src/AnotherTest.Api/Features/WeekForecast/GetWeekForecast.cs`:

- Add a nested record:
  ```csharp
  public record Hour(
      DateTimeOffset Time,             // step start, Norwegian offset (use ToNorway)
      double TemperatureC,             // instant.details.air_temperature
      double PrecipitationMm,          // next_1_hours, else next_6_hours, else 0; rounded to 1 decimal
      int PeriodHours,                 // 1 or 6: the period PrecipitationMm and SymbolCode cover
      double WindSpeedMps,             // instant.details.wind_speed
      double WindFromDirectionDegrees, // instant.details.wind_from_direction
      string? SymbolCode);             // summary.symbol_code of the same period
  ```
- Add `IReadOnlyList<Hour> Hours` as the last parameter of `Day`, ordered by time.
- In `Summarize`, build `Hours` from the same per-day group that the summary uses, so a step belongs to the Norwegian calendar day of its start time. Prefer `next_1_hours` over `next_6_hours` for both precipitation and symbol. A step with neither period gets precipitation 0, `PeriodHours` 1 and a null symbol.
- Add `wind_speed` and `wind_from_direction` (with `JsonPropertyName`) to the private `InstantDetails` record.
- Leave how `MinTemperatureC`, `MaxTemperatureC`, `PrecipitationMm` and the day's `SymbolCode` are computed unchanged.
- Follow CLAUDE.md: records, collection expressions, no `!`, no discard arms. Keep the "why" comments short.

`tests/AnotherTest.Api.Tests/Features/WeekForecast/GetWeekForecastTests.cs`:

- Add `wind_speed` and `wind_from_direction` to the fixture's `instant.details`.
- Mirror `Hour` in the test and assert the hours of the days. Cover: the one-hour period preferred over the six-hour one (precipitation and symbol), a six-hour step with `PeriodHours` 6, grouping by Norwegian day (the `2026-12-23T23:00:00Z` step belongs to 24 December), `Time` carrying the `+01:00` offset, and wind values passed through.
- Records with array or list members compare those members by reference, so compare `Hours` with sequence equality, or keep the existing `_expectedDays` assertions on a projection without hours. The existing tests (endpoint, hub, invalid place, bad gateway) must still pass.

## Done when

- `GET /week-forecast` returns `hours` for every day, as described above.
- `dotnet build AnotherTest.slnx`, `dotnet test AnotherTest.slnx` and `dotnet format AnotherTest.slnx --verify-no-changes` pass.

### 2. Frontend: tap a day card to show its temperature, precipitation and wind hour by hour

_Starts when task 1 is merged._

Part of the spec "Trykk på en dag og se temperatur, nedbør og vind time for time" (issue #13). This task does the frontend part. It needs the API task, which adds `hours` to each day of the week forecast.

## API data (already in place)

Each day in the `ForecastUpdated` message and in `GET /week-forecast` has:
```ts
hours: {
  time: string;                    // ISO with Norwegian offset, e.g. "2026-12-24T14:00:00+01:00"
  temperatureC: number;
  precipitationMm: number;
  periodHours: number;             // 1 or 6: the period precipitation and symbol cover
  windSpeedMps: number;
  windFromDirectionDegrees: number; // 0 = wind from the north, 90 = from the east
  symbolCode: string | null;
}[]
```
Days a few days ahead only have six-hourly steps (00, 06, 12, 18). Show them as intervals. Do not interpolate.

## Changes (all in `frontend/app/`)

1. **`hours.ts`**: new file with pure helpers, kept free of React like `chart-layout.ts`. Export the `Hour` type and:
   - `timeLabel(hour)`: `"14"` for a one-hour step, `"12–18"` for a six-hour step (en dash; `"18–24"` for the last one of the day). Parse the hour from the ISO string, not through `Date`, because the string already carries Norwegian time and the browser's time zone must not shift it.
   - `compassDirection(degrees)`: `N, NØ, Ø, SØ, S, SV, V, NV`, with 45° sectors centred on each point (337.5–<22.5 is `N`; 360 is `N`).
   - `windLabel(hour)`: e.g. `"4 m/s fra SV"`, with the speed rounded to a whole number.
2. **`hours.test.ts`**: Node test runner tests, in the same style as `places.test.ts` (import with the `.ts` extension). Cover `timeLabel` for 1- and 6-hour steps, including a `+02:00` time, `compassDirection` at 0, 22.4, 22.5, 180, 359 and 360, and the rounding in `windLabel`.
3. **`day-hours.tsx`**: new component `DayHours({ day })` that shows the selected day. A heading with the full Norwegian date (parse `${date}T12:00:00` as the other components do), then a table with the columns *Tid*, *Vær* (`describeSymbol`), *Temperatur* (rounded, `°`), *Nedbør* (`toFixed(1)` mm), *Vind* (`windLabel` plus a small inline SVG arrow rotated `windFromDirectionDegrees + 180` so it points the way the wind blows, `aria-hidden`). Wrap the table in `overflow-x-auto` so it scrolls on narrow screens. Use the same card style as the rest of the page (`rounded-xl bg-white p-4 shadow-sm`).
4. **`week-forecast.tsx`**:
   - Add `hours` to the `Day` type (reuse the `Hour` type from `hours.ts`).
   - Add `selectedDate: string | null` state. `DayCard` gets `selected` and `onSelect` props and renders its content in a `<button type="button" aria-pressed={selected}>` that fills the card. The selected card gets a visible highlight (for example `ring-2 ring-sky-600`), and the buttons keep a focus style.
   - Clicking a card toggles the selection: clicking the selected day again closes the panel. `selectPlace` resets the selection to `null`.
   - Render `<DayHours>` between the card grid and `<ForecastGraph>`, only when the current forecast contains `selectedDate`. A live update that drops the day (it has passed) then hides the panel without extra state handling.

The UI text is Norwegian bokmål. Do not change `forecast-graph.tsx`, `chart-layout.ts` or the connection handling.

## Done when

- `cd frontend && npm test` passes, with the new tests, and `npm run build` succeeds.
- Manual check with the API running: tapping today shows hourly rows, a day five days ahead shows six-hour rows, tapping the same day again closes the panel, and choosing another place closes it.

## Approval

The spec is approved in the factory, not by merging this PR. The approval covers the proposed tasks as the factory shows them: editing this file does not change them.
