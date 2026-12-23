import assert from "node:assert/strict";
import { test } from "node:test";
import { describePlace, forecastHubUrl, harestua, placesSearchUrl } from "./places.ts";

test("builds the search URL with an encoded, trimmed query", () => {
  assert.equal(placesSearchUrl("http://api", "  Tromsø "), "http://api/places?query=Troms%C3%B8");
});

test("asks the hub for the chosen place", () => {
  assert.equal(
    forecastHubUrl("http://api", { name: "Ål", region: null, country: null, latitude: 60.63, longitude: 8.5617 }),
    "http://api/hubs/week-forecast?name=%C3%85l&latitude=60.63&longitude=8.5617",
  );
});

test("describes a place with its region and country, skipping what is missing", () => {
  assert.equal(describePlace(harestua), "Harestua, Innlandet, Norge");
  assert.equal(
    describePlace({ name: "Bergen", region: null, country: "Tyskland", latitude: 54.41, longitude: 13.43 }),
    "Bergen, Tyskland",
  );
});
