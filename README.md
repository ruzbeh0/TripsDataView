# Trips View

Trips View adds transit and trip behavior analytics to Cities: Skylines II by recording trip data and presenting it in in-game charts and tables.

## What the mod does

- Shows trip-mode activity in multiple graphs:
  - Transit passengers per hour
  - Transit waiting times by mode
  - Passenger-kilometers traveled (PKT)
  - Trip purpose split
  - Worker commute-time distribution by education
- Provides route structure information:
  - Origin-destination summaries
  - Linked vs unlinked trip breakdowns

## Main views

### Linked and unlinked trips

- **Linked trips**: Complete trips from origin to destination, including transfers (Vehicle, Transit, Walk).
- **Unlinked transit trips**: Boardings per transit vehicle mode (Bus, Tram, Subway, Train, Ship, Airplane).

### Transit hourly passengers

Line chart showing passengers by mode for each in-game hour.

### Transit waiting time

Frequency distribution of waiting times, grouped by mode.

### Passenger-kilometers traveled (PKT)

PKT normalizes ridership by distance, helping compare modes that move different passenger volumes over different distances.

### Trip purpose

Hourly summaries of four purpose groups:
- Home based work
- Home based school
- Home based other
- Non home based

### Commute time distribution

Worker commute times are binned (10-minute buckets), split by education level.

### Origin-destination matrix

District-level matrix of trip origins and destinations, with outside-city/connection trips grouped as **other**.

## Access and behavior

- Open via the magnifying-glass icon in the top-left.
- Data for daily plots (for example trip purpose) builds over time; in a new city you may need a full day to fill enough data.

## Credits

- Based on Info Loom by Bruceyboy24804.

## Mod metadata

- **Mod ID**: 96619
- **Version**: 0.5.2
- **Game version target**: 1.6.*
- **Forum**: [Trips View mod thread](https://forum.paradoxplaza.com/forum/threads/trips-view-mod.1720582/)
- **GitHub**: [github.com/ruzbeh0/TripsDataView](https://github.com/ruzbeh0/TripsDataView)
- **Discord**: [Channel link](https://discord.com/channels/1024242828114673724/1317339995413024860)
