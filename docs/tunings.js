// Original web listening examples. Each band is [Hz, gain in dB, Q].
const tunings = [
  {
    "name": "Vocal",
    "bands": [
      [
        125,
        -2.8,
        0.7
      ],
      [
        1800,
        3.6,
        0.72
      ],
      [
        6800,
        -1.4,
        0.9
      ]
    ],
    "gain": -5.6
  },
  {
    "name": "Live",
    "bands": [
      [
        78,
        1.8,
        0.8
      ],
      [
        480,
        -2.0,
        0.78
      ],
      [
        7250,
        3.8,
        0.72
      ]
    ],
    "gain": -7.3
  },
  {
    "name": "Warm",
    "bands": [
      [
        112,
        4.2,
        0.8
      ],
      [
        2200,
        -2.4,
        0.84
      ],
      [
        8100,
        -2.2,
        0.76
      ]
    ],
    "gain": -9.0
  },
  {
    "name": "Flat",
    "bands": [],
    "gain": -6.6
  }
];
if (typeof module !== "undefined") module.exports = tunings;
