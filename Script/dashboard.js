document.addEventListener("DOMContentLoaded", function () {
    const dateElement = document.querySelector("[data-dashboard-date]");
    const clockElement = document.querySelector("[data-dashboard-clock]");

    if (dateElement) {
        dateElement.textContent = new Date().toLocaleDateString("en-IN", {
            weekday: "long",
            day: "numeric",
            month: "long",
            year: "numeric"
        });
    }

    function updateClock() {
        if (!clockElement) return;

        clockElement.textContent = new Date().toLocaleTimeString("en-IN", {
            hour: "2-digit",
            minute: "2-digit",
            second: "2-digit"
        });
    }

    updateClock();

    if (clockElement) {
        setInterval(updateClock, 1000);
    }
});