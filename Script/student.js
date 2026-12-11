document.addEventListener("DOMContentLoaded", function () {
    const searchInput = document.querySelector("#studentSearch");
    const studentTable = document.querySelector("#studentTable");

    if (!searchInput || !studentTable) return;

    searchInput.addEventListener("input", function () {
        const searchValue = searchInput.value.toLowerCase();

        studentTable.querySelectorAll("tbody tr").forEach(row => {
            row.style.display = row.textContent.toLowerCase().includes(searchValue)
                ? ""
                : "none";
        });
    });

    // Student status filter
    const statusFilter = document.querySelector("#studentStatusFilter");

    statusFilter?.addEventListener("change", function () {
        studentTable.querySelectorAll("tbody tr").forEach(row => {
            const status = (row.dataset.status || "").toLowerCase();

            row.style.display =
                !statusFilter.value ||
                    status === statusFilter.value.toLowerCase()
                    ? ""
                    : "none";
        });
    });
});