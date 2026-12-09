(() => {
    const openButton = document.getElementById("open-payment-modal");
    const dialog = document.getElementById("payment-dialog");
    const closeButton = document.getElementById("close-payment-modal");
    const form = document.getElementById("mock-payment-form");
    const submitButton = document.getElementById("submit-payment");
    const result = document.getElementById("payment-result");
    const table = document.getElementById("payment-history-table");
    const emptyMessage = document.getElementById("payment-history-empty");

    if (!openButton || !dialog || !form || !submitButton || !result) return;

    openButton.addEventListener("click", () => {
        result.hidden = true;
        result.textContent = "";
        result.className = "payment-result";
        dialog.showModal();
    });

    closeButton?.addEventListener("click", () => dialog.close());
    dialog.addEventListener("click", event => {
        if (event.target === dialog) dialog.close();
    });

    function showResult(message, succeeded) {
        result.textContent = message;
        result.className = `payment-result ${succeeded ? "success" : "failure"}`;
        result.hidden = false;
    }

    function appendPayment(payment) {
        if (!payment || !table) return;

        const body = table.tBodies[0];
        const row = document.createElement("tr");
        const values = [
            payment.referenceNumber,
            `₹${Number(payment.amount).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`,
            payment.method === "NetBanking" ? "Net Banking" : payment.method,
            payment.status,
            new Date(payment.createdAt).toLocaleString()
        ];

        values.forEach((value, index) => {
            const cell = document.createElement("td");
            if (index === 3) {
                const badge = document.createElement("span");
                badge.className = `payment-history-status ${payment.status === "Succeeded" ? "success" : "failure"}`;
                badge.textContent = value ?? "";
                cell.appendChild(badge);
            } else {
                cell.textContent = value ?? "";
            }
            row.appendChild(cell);
        });

        body.insertBefore(row, body.firstChild);
        table.style.display = "";
        if (emptyMessage) emptyMessage.hidden = true;
    }

    form.addEventListener("submit", async event => {
        event.preventDefault();
        submitButton.disabled = true;
        submitButton.textContent = "Processing…";

        try {
            const response = await fetch(form.action, {
                method: "POST",
                body: new FormData(form),
                headers: { Accept: "application/json" }
            });
            const data = await response.json().catch(() => ({}));

            if (response.status === 409) {
                showResult(data.message || "This bill has already been paid.", false);
                window.setTimeout(() => window.location.reload(), 1500);
                return;
            }

            if (!response.ok || !data.succeeded) {
                showResult(data.message || "The payment could not be processed. Please try again.", false);
                submitButton.disabled = false;
                submitButton.textContent = "Try Again";
                return;
            }

            const payment = data.body?.payment;
            if (!payment) {
                showResult("The payment response was incomplete. Please refresh the page to check its status.", false);
                submitButton.disabled = false;
                submitButton.textContent = "Try Again";
                return;
            }

            appendPayment(payment);
            if (payment.status === "Succeeded") {
                showResult(`Payment succeeded. Reference: ${payment.referenceNumber}`, true);
                submitButton.textContent = "Payment Complete";
                window.setTimeout(() => window.location.reload(), 1800);
            } else if (payment.status === "Failed") {
                showResult(data.body.message || "Payment failed. Your bill remains unpaid.", false);
                submitButton.disabled = false;
                submitButton.textContent = "Try Again";
            } else {
                showResult("The payment status could not be determined. Please refresh the page.", false);
                submitButton.disabled = false;
                submitButton.textContent = "Try Again";
            }
        } catch {
            showResult("Unable to contact the payment service. Please try again.", false);
            submitButton.disabled = false;
            submitButton.textContent = "Try Again";
        }
    });
})();
