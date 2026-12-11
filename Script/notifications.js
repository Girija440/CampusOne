document.addEventListener("DOMContentLoaded", function () {
    const scopeSelect = document.querySelector("#notifTargetScope");
    const classWrap = document.querySelector("#notifClassScopeWrap");
    const userWrap = document.querySelector("#notifUserScopeWrap");

    function syncComposerScopes() {
        if (!scopeSelect) return;
        const val = scopeSelect.value;
        if (classWrap) classWrap.style.display = val === "Class" ? "" : "none";
        if (userWrap) userWrap.style.display = val === "User" ? "" : "none";
    }

    if (scopeSelect) {
        scopeSelect.addEventListener("change", syncComposerScopes);
        syncComposerScopes();
    }
});