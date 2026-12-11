document.addEventListener("DOMContentLoaded", function () {
    const paymentForm = document.querySelector("#paymentForm");

    if (!paymentForm) return;

    paymentForm.addEventListener("submit", function (event) {
        if (!paymentForm.checkValidity()) {
            event.preventDefault();
            paymentForm.classList.add("was-validated");
            return;
        }

        const confirmed = confirm(
            "Are you sure you want to submit this payment record?"
        );

        if (!confirmed) {
            event.preventDefault();
        }
    });
});