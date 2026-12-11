document.addEventListener("DOMContentLoaded", function () {
    const attendanceInputs = document.querySelectorAll(
        "[name='AttendanceStatus']"
    );

    function updateSummary() {
        const counts = {
            Present: 0,
            Absent: 0,
            Late: 0,
            Leave: 0
        };

        attendanceInputs.forEach(input => {
            if (input.checked && Object.hasOwn(counts, input.value)) {
                counts[input.value]++;
            }
        });

        Object.entries(counts).forEach(([status, count]) => {
            const element = document.querySelector(
                `[data-attendance-count="${status}"]`
            );

            if (element) {
                element.textContent = count;
            }
        });
    }

    attendanceInputs.forEach(input => {
        input.addEventListener("change", updateSummary);
    });

    updateSummary();
});