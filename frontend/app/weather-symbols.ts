// Norwegian (bokmål) descriptions of MET Norway's weather symbols, worded as on yr.no.
// MET's own symbol list misspells two codes ("lightssleet…", "lightssnow…"), so both spellings are listed.
const descriptions: Record<string, string> = {
  clearsky: "Klarvær",
  fair: "Lettskyet",
  partlycloudy: "Delvis skyet",
  cloudy: "Skyet",
  fog: "Tåke",
  lightrain: "Lett regn",
  rain: "Regn",
  heavyrain: "Kraftig regn",
  lightrainandthunder: "Lett regn og torden",
  rainandthunder: "Regn og torden",
  heavyrainandthunder: "Kraftig regn og torden",
  lightrainshowers: "Lette regnbyger",
  rainshowers: "Regnbyger",
  heavyrainshowers: "Kraftige regnbyger",
  lightrainshowersandthunder: "Lette regnbyger og torden",
  rainshowersandthunder: "Regnbyger og torden",
  heavyrainshowersandthunder: "Kraftige regnbyger og torden",
  lightsleet: "Lett sludd",
  sleet: "Sludd",
  heavysleet: "Kraftig sludd",
  lightsleetandthunder: "Lett sludd og torden",
  sleetandthunder: "Sludd og torden",
  heavysleetandthunder: "Kraftig sludd og torden",
  lightsleetshowers: "Lette sluddbyger",
  sleetshowers: "Sluddbyger",
  heavysleetshowers: "Kraftige sluddbyger",
  lightsleetshowersandthunder: "Lette sluddbyger og torden",
  lightssleetshowersandthunder: "Lette sluddbyger og torden",
  sleetshowersandthunder: "Sluddbyger og torden",
  heavysleetshowersandthunder: "Kraftige sluddbyger og torden",
  lightsnow: "Lett snø",
  snow: "Snø",
  heavysnow: "Kraftig snø",
  lightsnowandthunder: "Lett snø og torden",
  snowandthunder: "Snø og torden",
  heavysnowandthunder: "Kraftig snø og torden",
  lightsnowshowers: "Lette snøbyger",
  snowshowers: "Snøbyger",
  heavysnowshowers: "Kraftige snøbyger",
  lightsnowshowersandthunder: "Lette snøbyger og torden",
  lightssnowshowersandthunder: "Lette snøbyger og torden",
  snowshowersandthunder: "Snøbyger og torden",
  heavysnowshowersandthunder: "Kraftige snøbyger og torden",
};

// MET Norway symbol codes look like "partlycloudy_day" or "lightsnowshowers_night".
export function describeSymbol(symbolCode: string | null): string {
  if (symbolCode === null) {
    return "–";
  }
  const name = symbolCode.replace(/_(day|night|polartwilight)$/, "");
  // A code MET adds later is still better shown raw than hidden.
  return Object.hasOwn(descriptions, name) ? descriptions[name] : name.charAt(0).toUpperCase() + name.slice(1);
}
