import { WeeklyForecast } from "@/components/WeeklyForecast";

export default function Home() {
  return (
    <main className="mx-auto max-w-5xl px-4 py-10">
      <h1 className="text-3xl font-bold">Weather in Harestua</h1>
      <p className="mt-1 text-slate-600">The coming week, updated live from MET Norway.</p>
      <WeeklyForecast />
    </main>
  );
}
