document.addEventListener("DOMContentLoaded", function () {
    const appLayout = document.querySelector(".app-layout");
    const sidebar = document.getElementById("sidebar") || document.querySelector(".sidebar");
    const toggle = document.getElementById("menuToggle") || document.querySelector(".sidebar-toggle");
    const overlay = document.getElementById("sidebarOverlay") || document.querySelector(".sidebar-overlay");

    if (!sidebar || !toggle) return;

    function closeMobileSidebar() {
        sidebar.classList.remove("open");
        overlay?.classList.remove("active");
    }

    toggle.addEventListener("click", function () {
        if (window.innerWidth <= 768) {
            sidebar.classList.toggle("open");
            overlay?.classList.toggle("active");
        } else {
            sidebar.classList.toggle("collapsed");
            appLayout?.classList.toggle("sidebar-collapsed");
        }
    });

    overlay?.addEventListener("click", closeMobileSidebar);

    sidebar.querySelectorAll("a.sidebar-link").forEach(link => {
        link.addEventListener("click", function () {
            if (window.innerWidth <= 768) {
                closeMobileSidebar();
            }
        });
    });

    window.addEventListener("resize", function () {
        if (window.innerWidth > 768) {
            closeMobileSidebar();
        }
    });
});