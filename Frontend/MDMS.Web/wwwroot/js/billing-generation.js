(() => {
    const form = document.getElementById("billing-generation-form");
    const startInput = document.getElementById("periodStart");
    const endInput = document.getElementById("periodEnd");
    const submitButton = document.getElementById("generate-bill-button");
    if (!form || !startInput || !endInput || !submitButton) return;

    const validatePeriod = () => {
        const invalid = Boolean(startInput.value && endInput.value && endInput.value <= startInput.value);
        endInput.setCustomValidity(invalid ? "Period end must be later than period start." : "");
        return !invalid;
    };

    startInput.addEventListener("change", validatePeriod);
    endInput.addEventListener("change", validatePeriod);
    form.addEventListener("submit", event => {
        if (!validatePeriod() || !form.reportValidity()) {
            event.preventDefault();
            return;
        }

        submitButton.disabled = true;
        submitButton.textContent = "Generating bill…";
        submitButton.setAttribute("aria-busy", "true");
    });
})();
