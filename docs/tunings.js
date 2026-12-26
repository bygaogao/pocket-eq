// Each band is [frequency in Hz, gain in dB, Q, type].
// The three profiles and Flat are level-matched on the bundled demo.
const tunings = [
  {
    "name": "Vocal",
    "gain": -6.4,
    "bands": [
      [135, -0.7, 0.7, "LSC"],
      [340, -0.8, 0.9, "PK"],
      [1750, 3, 0.9, "PK"],
      [5500, -1.5, 0.7, "HSC"]
    ]
  },
  {
    "name": "Live",
    "gain": -7.8,
    "bands": [
      [105, 3.3, 0.7, "LSC"],
      [430, -1.6, 0.75, "PK"],
      [3700, 1.2, 1, "PK"],
      [6200, 3, 0.7, "HSC"]
    ]
  },
  {
    "name": "Warm",
    "gain": -7.1,
    "bands": [
      [100, -1.5, 0.95, "PK"],
      [300, 3.2, 1, "PK"],
      [840, 0.9, 0.8, "PK"],
      [3100, -1.4, 0.7, "HSC"]
    ]
  },
  {"name": "Flat", "gain": -6.6, "bands": []}
];
if (typeof module !== "undefined") module.exports = tunings;
