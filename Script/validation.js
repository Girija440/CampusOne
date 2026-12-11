document.addEventListener("DOMContentLoaded", function () {
    const forms = document.querySelectorAll(".needs-validation");

    forms.forEach(form => {
        form.addEventListener("submit", function (event) {
            if (!form.checkValidity()) {
                event.preventDefault();
                event.stopPropagation();
            }

            form.classList.add("was-validated");
        });
    });

    // Name validation: letters and spaces only
    document.querySelectorAll("[data-validate-name]").forEach(input => {
        input.addEventListener("input", function () {
            const valid = /^[A-Za-z]+(?:[ ]+[A-Za-z]+)*$/.test(input.value);

            input.setCustomValidity(
                input.value === "" || valid
                    ? ""
                    : "Enter a valid name using letters only."
            );
        });
    });

    // Indian mobile number validation
    document.querySelectorAll("[data-validate-mobile]").forEach(input => {
        input.addEventListener("input", function () {
            const valid = /^[6-9]\d{9}$/.test(input.value);

            input.setCustomValidity(
                input.value === "" || valid
                    ? ""
                    : "Enter a valid 10-digit mobile number."
            );
        });
    });
});