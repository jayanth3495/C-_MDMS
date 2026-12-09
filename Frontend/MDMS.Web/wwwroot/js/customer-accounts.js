// Enterprise Admin: Customer Account Management.
// Confirmation before provisioning, a loading state, and a one-time CSV download built
// from the server's single provisioning response. Nothing is stored in the browser.
(function () {
  "use strict";

  const form = document.getElementById("provision-form");
  const dialog = document.getElementById("provision-dialog");
  const openButton = document.getElementById("provision-open");
  const confirmButton = document.getElementById("provision-confirm");
  const cancelButton = document.getElementById("provision-cancel");
  const loading = document.getElementById("provision-loading");

  if (form && dialog && openButton && confirmButton) {
    openButton.addEventListener("click", () => {
      if (typeof dialog.showModal === "function") dialog.showModal();
      else if (window.confirm("Provision End User logins for customers without one? Temporary passwords are shown only once.")) submit();
    });
    cancelButton?.addEventListener("click", () => dialog.close());
    confirmButton.addEventListener("click", () => {
      dialog.close();
      submit();
    });
  }

  function submit() {
    openButton.disabled = true;
    openButton.textContent = "Provisioning…";
    if (loading) loading.hidden = false;
    form.submit();
  }

  const csvSource = document.getElementById("credentials-csv");
  const downloadButton = document.getElementById("credentials-download");
  const savedStatus = document.getElementById("credentials-saved");
  if (!csvSource || !downloadButton) return;

  let csv;
  try { csv = JSON.parse(csvSource.textContent); }
  catch { downloadButton.disabled = true; return; }

  let saved = false;
  const fileName = "Customer-Login-Credentials.csv";

  // Warn before leaving: the passwords cannot be shown again.
  window.addEventListener("beforeunload", (event) => {
    if (saved) return;
    event.preventDefault();
    event.returnValue = "";
  });

  downloadButton.addEventListener("click", async () => {
    // UTF-8 BOM so spreadsheet applications read names correctly.
    const blob = new Blob(["﻿" + csv], { type: "text/csv;charset=utf-8" });
    try {
      if (typeof window.showSaveFilePicker === "function") {
        // Lets the administrator choose a folder outside the repository, e.g. Documents\MDMS-Credentials.
        const handle = await window.showSaveFilePicker({
          suggestedName: fileName,
          startIn: "documents",
          types: [{ description: "CSV file", accept: { "text/csv": [".csv"] } }]
        });
        const writable = await handle.createWritable();
        await writable.write(blob);
        await writable.close();
        markSaved(`Saved as ${handle.name}.`);
        return;
      }
    } catch (error) {
      if (error && error.name === "AbortError") return; // Cancelled by the administrator.
    }

    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(url), 0);
    markSaved("Downloaded to your browser's download folder. Move it to a secure folder outside the project.");
  });

  function markSaved(message) {
    saved = true;
    if (savedStatus) savedStatus.textContent = message;
  }
})();
