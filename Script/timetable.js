document.addEventListener("DOMContentLoaded", function () {
    // 1. Time range client-side check on Create / Edit forms
    const startTime = document.querySelector("#StartTime");
    const endTime = document.querySelector("#EndTime");

    if (startTime && endTime) {
        function validateTime() {
            if (!startTime.value || !endTime.value) {
                endTime.setCustomValidity("");
                return;
            }

            endTime.setCustomValidity(
                endTime.value <= startTime.value
                    ? "End time must be later than start time."
                    : ""
            );
        }

        startTime.addEventListener("change", validateTime);
        endTime.addEventListener("change", validateTime);
        validateTime();
    }

    // 2. Academic Year -> Standard filter cascade
    document.querySelectorAll("[data-filter-year]").forEach(yearSelect => {
        const form = yearSelect.closest("form");
        const classSelect = form ? form.querySelector("[data-filter-class]") : null;
        if (!classSelect) return;

        function syncClassesForYear() {
            const selectedYear = yearSelect.value;
            let selectedVisible = false;

            Array.from(classSelect.options).forEach(opt => {
                if (!opt.value) {
                    opt.hidden = false;
                    if (opt.selected) selectedVisible = true;
                    return;
                }
                const optYear = opt.getAttribute("data-year-id");
                const visible = !selectedYear || !optYear || optYear === selectedYear;
                opt.hidden = !visible;
                if (visible && opt.selected) selectedVisible = true;
            });

            if (!selectedVisible && classSelect.options.length > 0 && classSelect.selectedOptions[0]?.hidden) {
                classSelect.selectedIndex = 0;
                classSelect.dispatchEvent(new Event("change"));
            }
        }

        yearSelect.addEventListener("change", syncClassesForYear);
        syncClassesForYear();
    });

    // 3. Weekly Grid vs Table View tabs on Timetable Index
    const viewTabs = document.querySelectorAll("[data-timetable-view-tab]");
    const viewPanes = document.querySelectorAll("[data-timetable-view-pane]");

    if (viewTabs.length > 0 && viewPanes.length > 0) {
        function activateView(viewName) {
            viewTabs.forEach(tab => {
                const active = tab.getAttribute("data-timetable-view-tab") === viewName;
                tab.classList.toggle("active", active);
                tab.setAttribute("aria-selected", String(active));
            });
            viewPanes.forEach(pane => {
                const match = pane.getAttribute("data-timetable-view-pane") === viewName;
                pane.hidden = !match;
            });
            try {
                sessionStorage.setItem("campusone.timetableView", viewName);
            } catch {
                // Ignore storage errors in restricted environments
            }
        }

        viewTabs.forEach(tab => {
            tab.addEventListener("click", function () {
                const target = tab.getAttribute("data-timetable-view-tab");
                if (target) activateView(target);
            });
        });

        let savedView = "grid";
        try {
            const stored = sessionStorage.getItem("campusone.timetableView");
            if (stored === "grid" || stored === "list") savedView = stored;
        } catch {
            // Default to grid
        }
        activateView(savedView);
    }

    // 4. Live Assigned-Teacher guidance hint on Create / Edit
    const assignmentScript = document.getElementById("teacherAssignmentLookup");
    const hintBox = document.getElementById("assignedTeacherHint");
    const classInput = document.querySelector("#AcademicClassId");
    const sectionInput = document.querySelector("#SectionId");
    const subjectInput = document.querySelector("#SubjectId");
    const teacherInput = document.querySelector("#TeacherId");

    if (assignmentScript && hintBox && classInput && subjectInput) {
        let assignments = [];
        try {
            assignments = JSON.parse(assignmentScript.textContent || "[]");
        } catch {
            assignments = [];
        }

        function updateAssignmentHint() {
            const cId = Number(classInput.value || 0);
            const sId = Number(sectionInput?.value || 0);
            const subId = Number(subjectInput.value || 0);

            if (!cId || !subId) {
                hintBox.textContent = "Select a standard and subject to see assigned teachers.";
                return;
            }

            const matches = assignments.filter(a =>
                a.AcademicClassId === cId &&
                a.SubjectId === subId &&
                (!a.SectionId || !sId || a.SectionId === sId)
            );

            if (matches.length === 0) {
                const strong = document.createElement("strong");
                strong.textContent = "Notice: ";
                const em = document.createElement("em");
                em.textContent = "Teachers → Details";
                hintBox.replaceChildren(
                    strong,
                    document.createTextNode("No teacher assignment exists yet for this standard and subject. Assign the subject under "),
                    em,
                    document.createTextNode(" first.")
                );
                return;
            }

            const names = matches.map(m =>
                m.SectionName
                    ? `${m.TeacherName} (${m.SectionName} Sec)`
                    : `${m.TeacherName} (All Sections)`
            );
            const strongLabel = document.createElement("strong");
            strongLabel.textContent = "Assigned Teacher(s): ";
            hintBox.replaceChildren(strongLabel, document.createTextNode(names.join(", ")));

            // Auto-select single matching teacher if none selected yet
            if (teacherInput && !teacherInput.value && matches.length === 1) {
                teacherInput.value = String(matches[0].TeacherId);
            }
        }

        classInput.addEventListener("change", updateAssignmentHint);
        sectionInput?.addEventListener("change", updateAssignmentHint);
        subjectInput.addEventListener("change", updateAssignmentHint);
        updateAssignmentHint();
    }
});