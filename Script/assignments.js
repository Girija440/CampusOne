document.addEventListener("DOMContentLoaded", function () {
    document.querySelectorAll("[data-filter-year]").forEach(yearSelect => {
        const form = yearSelect.closest("form");
        const classSelect = form ? form.querySelector("[data-filter-class]") : null;
        if (!classSelect) return;

        function syncClasses() {
            const selectedYear = yearSelect.value;
            let currentVisible = false;
            Array.from(classSelect.options).forEach(opt => {
                if (!opt.value) {
                    opt.hidden = false;
                    if (opt.selected) currentVisible = true;
                    return;
                }
                const optYear = opt.getAttribute("data-year-id");
                const visible = !selectedYear || !optYear || optYear === selectedYear;
                opt.hidden = !visible;
                if (visible && opt.selected) currentVisible = true;
            });
            if (!currentVisible && classSelect.options.length > 0 && classSelect.selectedOptions[0]?.hidden) {
                classSelect.selectedIndex = 0;
                classSelect.dispatchEvent(new Event("change"));
            }
        }

        yearSelect.addEventListener("change", syncClasses);
        syncClasses();
    });

    const assignedInput = document.querySelector("#AssignedDate");
    const dueInput = document.querySelector("#DueDate");
    if (assignedInput && dueInput) {
        function validateDates() {
            if (!assignedInput.value || !dueInput.value) {
                dueInput.setCustomValidity("");
                return;
            }
            dueInput.setCustomValidity(
                dueInput.value < assignedInput.value
                    ? "Due date cannot be earlier than the assigned date."
                    : ""
            );
        }
        assignedInput.addEventListener("change", validateDates);
        dueInput.addEventListener("change", validateDates);
    }
});

