document.addEventListener("DOMContentLoaded", function () {
    const obtainedMarks = document.querySelector("#ObtainedMarks");
    const maximumMarks = document.querySelector("#MaximumMarks");
    const percentageDisplay = document.querySelector("#percentageDisplay");

    if (!obtainedMarks || !maximumMarks || !percentageDisplay) return;

    function calculatePercentage() {
        const obtained = Number(obtainedMarks.value);
        const maximum = Number(maximumMarks.value);

        if (
            obtainedMarks.value === "" ||
            maximumMarks.value === "" ||
            maximum <= 0 ||
            obtained < 0 ||
            obtained > maximum
        ) {
            percentageDisplay.textContent = "--";
            return;
        }

        const percentage = (obtained / maximum) * 100;

        percentageDisplay.textContent = percentage.toFixed(2) + "%";
    }

    obtainedMarks.addEventListener("input", calculatePercentage);
    maximumMarks.addEventListener("input", calculatePercentage);
});