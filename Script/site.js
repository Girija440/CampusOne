document.addEventListener("DOMContentLoaded", function () {
    console.log("CampusOne loaded successfully.");

    // Current year
    document.querySelectorAll("[data-current-year]").forEach(element => {
        element.textContent = new Date().getFullYear();
    });

    // Header & button dropdown toggles
    document.querySelectorAll("[data-dropdown-toggle]").forEach(trigger => {
        trigger.addEventListener("click", function (event) {
            event.stopPropagation();
            const targetId = trigger.getAttribute("data-dropdown-toggle");
            const menu = targetId ? document.getElementById(targetId) : null;
            if (!menu) return;

            const willOpen = !menu.classList.contains("show");
            document.querySelectorAll(".dropdown-menu.show").forEach(m => m.classList.remove("show"));
            if (willOpen) {
                menu.classList.add("show");
            }
            trigger.setAttribute("aria-expanded", String(willOpen));
        });
    });

    // Close dropdowns on outside click or Escape
    document.addEventListener("click", function (event) {
        document.querySelectorAll(".dropdown-menu.show").forEach(menu => {
            if (!menu.parentElement || !menu.parentElement.contains(event.target)) {
                menu.classList.remove("show");
            }
        });
    });

    document.addEventListener("keydown", function (event) {
        if (event.key === "Escape") {
            document.querySelectorAll(".dropdown-menu.show").forEach(menu => {
                menu.classList.remove("show");
            });
        }
    });

    // Password visibility toggle
    document.querySelectorAll("[data-toggle-password]").forEach(button => {
        button.addEventListener("click", function () {
            const targetId = button.getAttribute("data-toggle-password");
            const input = targetId ? document.getElementById(targetId) : null;
            if (!input) return;

            const isPassword = input.type === "password";
            input.type = isPassword ? "text" : "password";

            const icon = button.querySelector(".co-icon");
            if (icon) {
                icon.style.setProperty(
                    "--icon-url",
                    isPassword ? "url('/Icons/eye-off.svg')" : "url('/Icons/eye.svg')"
                );
            }

            button.setAttribute("aria-pressed", String(isPassword));
            button.setAttribute("aria-label", isPassword ? "Hide password" : "Show password");
        });
    });

    // Universal live table search ([data-table-search="#tableId"])
    document.querySelectorAll("[data-table-search]").forEach(input => {
        const selector = input.getAttribute("data-table-search");
        const table = selector ? document.querySelector(selector) : null;
        if (!table) return;

        input.addEventListener("input", function () {
            const q = input.value.toLowerCase().trim();
            table.querySelectorAll("tbody tr").forEach(row => {
                const text = (row.textContent || "").toLowerCase();
                row.style.display = text.includes(q) ? "" : "none";
            });
        });
    });

    // Dynamic Class -> Group -> Section / Subject select cascade
    document.querySelectorAll("[data-filter-class]").forEach(classSelect => {
        const form = classSelect.closest("form");
        if (!form) return;

        const groupSelect = form.querySelector("[data-filter-group]");
        const groupWrap = form.querySelector("[data-group-wrapper]");
        const sectionSelects = form.querySelectorAll("[data-filter-section]");
        const subjectSelects = form.querySelectorAll("[data-filter-subject]");

        function syncSelectVisibility(selectEl, predicate) {
            if (!selectEl) return;
            let currentVisible = false;
            Array.from(selectEl.options).forEach(opt => {
                if (!opt.value) {
                    opt.hidden = false;
                    if (opt.selected) currentVisible = true;
                    return;
                }
                const show = predicate(opt);
                opt.hidden = !show;
                if (show && opt.selected) currentVisible = true;
            });
            if (!currentVisible && selectEl.options.length > 0 && selectEl.selectedOptions[0]?.hidden) {
                selectEl.selectedIndex = 0;
            }
        }

        function applyCascade() {
            const selectedClassId = classSelect.value;
            const selectedClassOpt = classSelect.selectedOptions[0];
            const isHigherSecondary = selectedClassOpt?.getAttribute("data-higher-secondary") === "true";

            if (groupSelect) {
                syncSelectVisibility(groupSelect, opt => {
                    const optClass = opt.getAttribute("data-class-id");
                    return !optClass || !selectedClassId || optClass === selectedClassId;
                });

                if (groupWrap) {
                    const hasMatchingGroup = Array.from(groupSelect.options).some(o => o.value && !o.hidden);
                    groupWrap.style.display = (!selectedClassId || isHigherSecondary || hasMatchingGroup) ? "" : "none";
                    if (!isHigherSecondary && selectedClassId && !hasMatchingGroup) {
                        groupSelect.selectedIndex = 0;
                    }
                }
            }

            const selectedGroupId = groupSelect ? groupSelect.value : "";

            sectionSelects.forEach(sel => {
                syncSelectVisibility(sel, opt => {
                    const optClass = opt.getAttribute("data-class-id");
                    const optGroup = opt.getAttribute("data-group-id") || "";
                    if (selectedClassId && optClass && optClass !== selectedClassId) return false;
                    if (selectedGroupId && optGroup && optGroup !== selectedGroupId) return false;
                    return true;
                });
            });

            subjectSelects.forEach(sel => {
                syncSelectVisibility(sel, opt => {
                    const optClass = opt.getAttribute("data-class-id");
                    const optGroups = (opt.getAttribute("data-group-ids") || "").split(",").filter(Boolean);
                    if (selectedClassId && optClass && optClass !== selectedClassId) return false;
                    if (selectedGroupId && optGroups.length > 0 && !optGroups.includes(selectedGroupId)) return false;
                    return true;
                });
            });
        }

        classSelect.addEventListener("change", applyCascade);
        if (groupSelect) {
            groupSelect.addEventListener("change", applyCascade);
        }
        applyCascade();
    });

    // Dynamic Standard -> Subject Checkbox checklist filter (Groups / Streams page)
    document.querySelectorAll("[data-subject-checklist-class]").forEach(classSelect => {
        const targetId = classSelect.getAttribute("data-subject-checklist-class");
        const container = targetId ? document.getElementById(targetId) : null;
        if (!container) return;

        function filterCheckboxes() {
            const selectedClassId = classSelect.value;
            let visibleCount = 0;
            container.querySelectorAll("[data-subject-item]").forEach(item => {
                const itemClassId = item.getAttribute("data-class-id");
                const show = !selectedClassId || itemClassId === selectedClassId;
                item.style.display = show ? "" : "none";
                const cb = item.querySelector("input[type='checkbox']");
                if (cb && !show) {
                    cb.checked = false;
                }
                if (show) visibleCount++;
            });
            const emptyHint = container.querySelector("[data-checklist-empty]");
            if (emptyHint) {
                emptyHint.style.display = visibleCount === 0 ? "" : "none";
            }
        }

        classSelect.addEventListener("change", filterCheckboxes);
        filterCheckboxes();
    });

    // Loading state & duplicate-submit guard for Google OAuth button
    document.querySelectorAll("form.google-auth-form").forEach(form => {
        form.addEventListener("submit", function (event) {
            const btn = form.querySelector("[data-google-btn]");
            if (!btn) return;
            if (btn.disabled || form.dataset.submitting === "true") {
                event.preventDefault();
                return;
            }
            form.dataset.submitting = "true";
            btn.classList.add("is-loading");
            btn.disabled = true;
            const label = btn.querySelector("[data-google-label]");
            if (label) {
                label.textContent = "Redirecting to Google...";
            }
        });
    });

    // Loading state & duplicate-submit guard for auth forms (Forgot/Reset Password)
    document.querySelectorAll("form.auth-loading-form").forEach(form => {
        form.addEventListener("submit", function (event) {
            if (event.defaultPrevented) {
                return;
            }

            if (typeof form.checkValidity === "function" && !form.checkValidity()) {
                return;
            }

            if (window.jQuery && window.jQuery.validator && typeof window.jQuery(form).valid === "function") {
                if (!window.jQuery(form).valid()) {
                    return;
                }
            }

            const btn = form.querySelector("[data-submit-loading]");
            if (!btn) return;

            if (btn.disabled || form.dataset.submitting === "true") {
                event.preventDefault();
                return;
            }

            form.dataset.submitting = "true";
            btn.classList.add("is-loading");
            btn.disabled = true;
            const label = btn.querySelector("[data-submit-label]");
            const loadingText = btn.getAttribute("data-loading-text");
            if (label && loadingText) {
                if (!label.dataset.originalText) {
                    label.dataset.originalText = label.textContent;
                }
                label.textContent = loadingText;
            }
        });
    });

    // Reset loading states if restored from browser back-forward cache
    window.addEventListener("pageshow", function () {
        document.querySelectorAll("form.auth-loading-form, form.google-auth-form").forEach(form => {
            delete form.dataset.submitting;
            form.querySelectorAll("[data-submit-loading], [data-google-btn]").forEach(btn => {
                btn.disabled = false;
                btn.classList.remove("is-loading");
                const label = btn.querySelector("[data-submit-label]");
                if (label && label.dataset.originalText) {
                    label.textContent = label.dataset.originalText;
                }
            });
        });
    });

    // Auto-submit forms on filter select changes without inline Razor JS
    document.querySelectorAll("[data-auto-submit]").forEach(control => {
        control.addEventListener("change", function () {
            const form = control.closest("form");
            if (form) form.submit();
        });
    });

    // Copy-to-clipboard buttons (e.g., one-time reset code display)
    document.querySelectorAll("[data-copy-target]").forEach(btn => {
        btn.addEventListener("click", async function () {
            const targetId = btn.getAttribute("data-copy-target");
            const el = targetId ? document.getElementById(targetId) : null;
            const text = el ? (el.textContent || "").trim() : "";
            if (!text || !navigator.clipboard) return;

            try {
                await navigator.clipboard.writeText(text);
                const orig = btn.textContent;
                btn.textContent = "Copied";
                setTimeout(() => { btn.textContent = orig; }, 2000);
            } catch { }
        });
    });

    // Live database-backed notification polling (bell badge, dropdown, and admin dashboard alerts)
    const headerNotifBadge = document.getElementById("headerNotifBadge");
    const headerNotifList = document.getElementById("headerNotifList");
    const headerNotifMenuCount = document.getElementById("headerNotifMenuCount");
    const headerNotifMarkAllWrap = document.getElementById("headerNotifMarkAllWrap");

    function renderNotificationDropdown(items) {
        if (!headerNotifList) return;
        headerNotifList.textContent = "";

        if (!Array.isArray(items) || items.length === 0) {
            const empty = document.createElement("div");
            empty.className = "notif-dropdown-empty";
            empty.textContent = "No notifications waiting for your attention.";
            headerNotifList.appendChild(empty);
            return;
        }

        items.forEach(item => {
            const btn = document.createElement("button");
            btn.type = "button";
            btn.dataset.notifOpen = item.openUrl || "";
            btn.className = "notif-dropdown-item" + (item.isRead ? "" : " unread");
            btn.style.width = "100%";
            btn.style.textAlign = "left";
            btn.style.background = "transparent";
            btn.style.border = "0";
            btn.style.cursor = "pointer";

            const titleEl = document.createElement("div");
            titleEl.className = "notif-dropdown-title";
            titleEl.textContent = item.title || "Notification";

            const msgEl = document.createElement("div");
            msgEl.className = "notif-dropdown-msg";
            msgEl.textContent = item.message || "";

            const timeEl = document.createElement("div");
            timeEl.className = "notif-dropdown-time";
            timeEl.textContent = (item.createdAt || "") + " • " + (item.isRead ? "Read" : "Unread");

            btn.appendChild(titleEl);
            btn.appendChild(msgEl);
            btn.appendChild(timeEl);
            headerNotifList.appendChild(btn);
        });
    }

    function renderDashboardLiveNotifications(items) {
        const dashFeed = document.querySelector("[data-live-notif-feed]");
        if (!dashFeed) return;
        dashFeed.textContent = "";

        if (!Array.isArray(items) || items.length === 0) {
            const emptyWrap = document.createElement("div");
            emptyWrap.className = "dashboard-empty";
            const msg = document.createElement("p");
            msg.textContent = "No recent notifications or password reset alerts.";
            emptyWrap.appendChild(msg);
            dashFeed.appendChild(emptyWrap);
            return;
        }

        items.slice(0, 5).forEach(item => {
            const row = document.createElement("button");
            row.type = "button";
            row.dataset.notifOpen = item.openUrl || "";
            row.className = "activity-item";
            row.style.width = "100%";
            row.style.textAlign = "left";
            row.style.background = "transparent";
            row.style.border = "0";
            row.style.cursor = "pointer";

            const dot = document.createElement("span");
            dot.className = "activity-dot";
            if (!item.isRead) {
                dot.style.background = "var(--royal-purple)";
            }

            const body = document.createElement("div");
            const h4 = document.createElement("h4");
            h4.textContent = (item.title || "Notification") + (item.isRead ? "" : " (Unread)");
            const p = document.createElement("p");
            p.textContent = item.message || "";
            const small = document.createElement("small");
            small.textContent = item.createdAt || "";

            body.appendChild(h4);
            body.appendChild(p);
            body.appendChild(small);
            row.appendChild(dot);
            row.appendChild(body);
            dashFeed.appendChild(row);
        });
    }

    document.addEventListener("submit", function (e) {
        const form = e.target;
        if (!(form instanceof HTMLFormElement)) return;
        const msg = form.getAttribute("data-confirm");
        if (msg && !window.confirm(msg)) {
            e.preventDefault();
        }
    });

    document.addEventListener("click", function (e) {
        const printBtn = e.target.closest("[data-print]");
        if (printBtn) {
            e.preventDefault();
            window.print();
            return;
        }

        const notifBtn = e.target.closest("[data-notif-open]");
        if (!notifBtn) return;

        const openUrl = notifBtn.getAttribute("data-notif-open");
        if (!openUrl || !openUrl.startsWith("/")) {
            window.location.href = "/Notification";
            return;
        }

        const tokenInput = document.querySelector('input[name="__RequestVerificationToken"]');
        if (!tokenInput || !tokenInput.value) {
            window.location.href = "/Notification";
            return;
        }

        const postForm = document.createElement("form");
        postForm.method = "POST";
        postForm.action = openUrl;
        const tokenField = document.createElement("input");
        tokenField.type = "hidden";
        tokenField.name = "__RequestVerificationToken";
        tokenField.value = tokenInput.value;
        postForm.appendChild(tokenField);
        document.body.appendChild(postForm);
        postForm.submit();
    });

    async function pollNotifications() {
        if (!headerNotifBadge && !headerNotifList) return;
        try {
            const resp = await fetch("/Notification/UnreadSummary", {
                method: "GET",
                credentials: "same-origin",
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            if (!resp.ok) return;

            const data = await resp.json();
            const count = typeof data.unreadCount === "number" ? data.unreadCount : 0;

            if (headerNotifBadge) {
                headerNotifBadge.textContent = count > 99 ? "99+" : String(count);
                headerNotifBadge.classList.toggle("is-hidden", count === 0);
            }
            if (headerNotifMenuCount) {
                headerNotifMenuCount.textContent = String(count);
            }
            if (headerNotifMarkAllWrap) {
                headerNotifMarkAllWrap.classList.toggle("is-hidden", count === 0);
            }

            renderNotificationDropdown(data.items);
            renderDashboardLiveNotifications(data.items);

            if (typeof data.pendingResetRequestsCount === "number") {
                document.querySelectorAll("[data-live-pending-resets]").forEach(el => {
                    el.textContent = String(data.pendingResetRequestsCount);
                });
            }
        } catch {
            // Silent retry on transient network hiccups; never throw console errors
        }
    }

    if (headerNotifBadge || headerNotifList) {
        setInterval(pollNotifications, 10000);
        document.addEventListener("visibilitychange", function () {
            if (!document.hidden) {
                pollNotifications();
            }
        });
    }
});