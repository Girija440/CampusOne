document.addEventListener("DOMContentLoaded", function () {
    const tabs = document.querySelectorAll("[data-report-tab]");
    const panels = document.querySelectorAll("[data-report-panel]");

    if (tabs.length > 0 && panels.length > 0) {
        function activateTab(tabName) {
            tabs.forEach(t => {
                const active = t.getAttribute("data-report-tab") === tabName;
                t.classList.toggle("active", active);
                t.setAttribute("aria-selected", String(active));
            });
            panels.forEach(p => {
                const match = p.getAttribute("data-report-panel") === tabName;
                p.hidden = !match;
            });
            const activeTabInput = document.querySelector("#activeReportTab");
            if (activeTabInput) activeTabInput.value = tabName;
        }

        tabs.forEach(t => {
            t.addEventListener("click", function () {
                const target = t.getAttribute("data-report-tab");
                if (target) activateTab(target);
            });
        });

        const initial = document.querySelector("#activeReportTab")?.value || "overview";
        activateTab(initial);
    }
});

