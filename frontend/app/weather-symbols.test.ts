import assert from "node:assert/strict";
import { test } from "node:test";
import { describeSymbol } from "./weather-symbols.ts";

test("describes symbols in Norwegian, ignoring the time-of-day suffix", () => {
  assert.equal(describeSymbol("clearsky_day"), "Klarvær");
  assert.equal(describeSymbol("partlycloudy_night"), "Delvis skyet");
  assert.equal(describeSymbol("lightsnowshowers_polartwilight"), "Lette snøbyger");
  assert.equal(describeSymbol("heavyrainandthunder"), "Kraftig regn og torden");
});

test("describes MET's misspelled codes", () => {
  assert.equal(describeSymbol("lightssnowshowersandthunder_day"), "Lette snøbyger og torden");
  assert.equal(describeSymbol("lightssleetshowersandthunder_night"), "Lette sluddbyger og torden");
});

test("shows a dash when there is no symbol", () => {
  assert.equal(describeSymbol(null), "–");
});

test("falls back to the capitalized code for unknown symbols", () => {
  assert.equal(describeSymbol("hail_day"), "Hail");
  assert.equal(describeSymbol("toString"), "ToString");
});
