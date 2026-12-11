document.addEventListener("DOMContentLoaded", function () {
    const fileInputs = document.querySelectorAll(".admission-file-input");

    fileInputs.forEach(input => {
        input.addEventListener("change", function () {
            const file = input.files[0];

            if (!file) return;

            const allowedExtensions = ["jpg", "jpeg", "png", "pdf"];
            const extension = file.name.split(".").pop().toLowerCase();

            if (!allowedExtensions.includes(extension)) {
                alert("Only JPG, JPEG, PNG and PDF files are allowed.");
                input.value = "";
                return;
            }

            if (file.size > 5 * 1024 * 1024) {
                alert("File size must not exceed 5 MB.");
                input.value = "";
                return;
            }

            const display = document.querySelector(
                `[data-file-name="${input.id}"]`
            );

            if (display) {
                display.textContent = file.name;
            }
        });
    });

    // Admission form confirmation
    const form = document.querySelector("#admissionForm");

    if (form) {
        form.addEventListener("submit", function (event) {
            if (!form.checkValidity()) {
                event.preventDefault();
                form.classList.add("was-validated");
            }
        });
    }
});