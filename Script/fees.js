document.addEventListener("DOMContentLoaded", function () {
    const totalAmount = document.querySelector("#TotalAmount");
    const paidAmount = document.querySelector("#PaidAmount");
    const balanceDisplay = document.querySelector("#BalanceAmount");

    if (!totalAmount || !paidAmount || !balanceDisplay) return;

    function calculateBalance() {
        const total = Number(totalAmount.value);
        const paid = Number(paidAmount.value);

        if (
            totalAmount.value === "" ||
            paidAmount.value === "" ||
            total < 0 ||
            paid < 0 ||
            paid > total
        ) {
            balanceDisplay.textContent = "--";
            return;
        }

        balanceDisplay.textContent = (total - paid).toFixed(2);
    }

    totalAmount.addEventListener("input", calculateBalance);
    paidAmount.addEventListener("input", calculateBalance);
});