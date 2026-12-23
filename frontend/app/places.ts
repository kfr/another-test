// Mirrors SearchPlaces.Place in the API.
export type Place = {
  name: string;
  region: string | null;
  country: string | null;
  latitude: number;
  longitude: number;
};

// The forecast shown before the user searches for another place.
export const harestua: Place = {
  name: "Harestua",
  region: "Innlandet",
  country: "Norge",
  latitude: 60.1955,
  longitude: 10.7128,
};

export function placesSearchUrl(apiUrl: string, query: string): string {
  return `${apiUrl}/places?${new URLSearchParams({ query: query.trim() })}`;
}

// The hub sends the forecast for the place in the connection's query string.
export function forecastHubUrl(apiUrl: string, place: Place): string {
  const query = new URLSearchParams({
    name: place.name,
    latitude: String(place.latitude),
    longitude: String(place.longitude),
  });
  return `${apiUrl}/hubs/week-forecast?${query}`;
}

// Many places share a name, so the region and country tell them apart in the search results.
export function describePlace(place: Place): string {
  return [place.name, place.region, place.country].filter((part) => part).join(", ");
}
