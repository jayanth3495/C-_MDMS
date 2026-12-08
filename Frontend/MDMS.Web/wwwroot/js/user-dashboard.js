
document.addEventListener("DOMContentLoaded", () => {
  const canvas = document.getElementById("consumptionChart");
  const dataElement = document.getElementById("consumption-chart-data");

  if (!canvas || !dataElement) {
    console.warn("Consumption chart canvas or data element was not found.");
    return;
  }

  if (typeof Chart === "undefined") {
    console.error(
      "Chart.js is not loaded. Check the Chart.js script reference.",
    );
    return;
  }

  let buckets;

  try {
    buckets = JSON.parse(dataElement.textContent.trim());
  } catch (error) {
    console.error("Unable to parse consumption chart data:", error);
    return;
  }

  if (!Array.isArray(buckets) || buckets.length === 0) {
    console.warn("No consumption buckets available.");
    return;
  }

  // Use the End User language translation helper when available.
  // English remains the fallback.
  const translate = (text) => {
    if (typeof window.mdmsTranslate === "function") {
      return window.mdmsTranslate(text);
    }

    return text;
  };

  const isHindi =
    typeof window.mdmsGetLanguage === "function" &&
    window.mdmsGetLanguage() === "hi";

  const labels = buckets.map(
    (item) => item.label ?? item.Label ?? "Unknown",
  );

  const consumption = buckets.map((item) => {
    const value = Number(item.consumptionKwh ?? item.ConsumptionKwh ?? 0);

    return Number.isFinite(value) ? value : 0;
  });

  const readingCounts = buckets.map((item) => {
    const value = Number(item.readingCount ?? item.ReadingCount ?? 0);

    return Number.isFinite(value) ? value : 0;
  });

  const context = canvas.getContext("2d");

  if (!context) {
    console.error("Unable to initialize consumption chart canvas.");
    return;
  }

  // Prevent duplicate charts if this script is initialized again.
  const existingChart = Chart.getChart(canvas);

  if (existingChart) {
    existingChart.destroy();
  }

  new Chart(context, {
    type: "line",

    data: {
      labels,

      datasets: [
        {
          label: translate("Consumption (kWh)"),
          data: consumption,

          borderColor: "#2563eb",
          backgroundColor: "rgba(37, 99, 235, 0.12)",

          borderWidth: 3,
          fill: true,
          tension: 0.35,

          pointRadius: 4,
          pointHoverRadius: 7,
          pointBackgroundColor: "#2563eb",
          pointBorderWidth: 2,
          pointBorderColor: "#ffffff",
        },
      ],
    },

    options: {
      responsive: true,
      maintainAspectRatio: false,

      interaction: {
        intersect: false,
        mode: "index",
      },

      plugins: {
        legend: {
          display: true,
          position: "top",
        },

        tooltip: {
          callbacks: {
            label: function (chartContext) {
              const index = chartContext.dataIndex;
              const value = chartContext.parsed.y;
              const count = readingCounts[index];

              const formattedValue = Number(value).toFixed(2);

              if (isHindi) {
                return [
                  `खपत: ${formattedValue} kWh`,
                  `रीडिंग: ${count}`,
                ];
              }

              return [
                `Consumption: ${formattedValue} kWh`,
                `Readings: ${count}`,
              ];
            },
          },
        },
      },

      scales: {
        y: {
          beginAtZero: true,

          title: {
            display: true,
            text: translate("Consumption (kWh)"),
          },
        },

        x: {
          title: {
            display: true,
            text: isHindi ? "रीडिंग अवधि" : "Reading Period",
          },
        },
      },
    },
  });

  console.log("Consumption chart initialized:", {
    labels,
    consumption,
    readingCounts,
    language: isHindi ? "hi" : "en",
  });
});
