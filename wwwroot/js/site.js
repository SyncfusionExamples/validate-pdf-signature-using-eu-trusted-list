(() => {
    const form = document.getElementById("validate-form");
    const fileInput = document.getElementById("file");
    const fileLabel = document.getElementById("file-label");
    const dropZone = document.getElementById("drop-zone");
    const validateButton = document.getElementById("validate-button");
    const message = document.getElementById("message");
    const results = document.getElementById("results");

    // ---------------------------------------------------------------------
    // File selection (button or drag and drop).
    // ---------------------------------------------------------------------
    function onFileSelected() {
        const file = fileInput.files[0];
        fileLabel.textContent = file ? file.name : "Choose a PDF file or drag it here";
        validateButton.disabled = !file;
    }

    fileInput.addEventListener("change", onFileSelected);

    ["dragenter", "dragover"].forEach(type => dropZone.addEventListener(type, e => {
        e.preventDefault();
        dropZone.classList.add("dragover");
    }));
    ["dragleave", "drop"].forEach(type => dropZone.addEventListener(type, e => {
        e.preventDefault();
        dropZone.classList.remove("dragover");
    }));
    dropZone.addEventListener("drop", e => {
        if (e.dataTransfer.files.length) {
            fileInput.files = e.dataTransfer.files;
            onFileSelected();
        }
    });

    // ---------------------------------------------------------------------
    // Validate: upload the PDF to the API and show the result.
    // ---------------------------------------------------------------------
    form.addEventListener("submit", async e => {
        e.preventDefault();
        const file = fileInput.files[0];
        if (!file) return;

        const data = new FormData();
        data.append("file", file);

        validateButton.disabled = true;
        validateButton.textContent = "Validating…";
        showMessage("");
        results.hidden = true;

        try {
            const response = await fetch("/api/signatures/validate", { method: "POST", body: data });
            const body = await response.json().catch(() => null);

            if (!response.ok) {
                showMessage(body?.error ?? `Validation failed (HTTP ${response.status}).`, "error");
                return;
            }

            renderResults(body);
        } catch (err) {
            showMessage(`Validation failed: ${err.message}`, "error");
        } finally {
            validateButton.disabled = !fileInput.files[0];
            validateButton.textContent = "Validate";
        }
    });

    function renderResults(result) {
        if (result.signatureCount === 0) {
            showMessage(`"${result.fileName}" does not contain any signed signature field.`, "info");
            return;
        }

        results.innerHTML = result.signatures.map((s, i) => renderSignature(s, i, result.signatureCount)).join("");
        results.hidden = false;
    }

    function renderSignature(s, index, count) {
        const t = s.trustedList;
        const title = count > 1 ? `Signature ${index + 1} of ${count}: ${s.name ?? ""}` : `Signature: ${s.name ?? ""}`;

        const summary = [
            badge(s.isSignatureValid ? "Signature valid" : "Signature invalid", s.isSignatureValid ? "ok" : "bad"),
            badge(s.isDocumentModified ? "Document modified" : "Document not modified", s.isDocumentModified ? "bad" : "ok"),
            t ? badge(t.isTrusted ? "Trusted by EU LOTL" : "Not trusted by EU LOTL", t.isTrusted ? "ok" : "bad") : "",
            t ? badge(t.isQualified ? "Qualified (eIDAS)" : "Not qualified", t.isQualified ? "ok" : "neutral") : ""
        ].join("");

        const signatureDetails = details([
            ["Signer", s.signer],
            ["Signature status", s.signatureStatus],
            ["Cryptographic standard", s.cryptographicStandard],
            ["Digest algorithm", s.digestAlgorithm]
        ]);

        let trustSection = "<p>No trusted list result was produced.</p>";
        if (t) {
            const trustDetails = details([
                ["Trust service provider", t.serviceProvider],
                ["Trust service", t.service],
                ["Country", t.country],
                ["Service type", t.serviceType],
                ["Service status", t.serviceStatus]
            ]);

            const path = t.certificatePath.length
                ? `<h3>Certificate path</h3><ul class="path">${t.certificatePath.map(p => `
                    <li class="${p.isTrustAnchor ? "anchor" : ""}">${escapeHtml(p.subject)}
                    <br /><small>${escapeHtml(p.source)}${p.isTrustAnchor ? " · trust anchor" : ""}</small></li>`).join("")}</ul>`
                : "";

            trustSection = `<h3>EU trusted list result</h3>${trustDetails}${path}`;
        }

        // Trusted list errors are also part of the validation errors, so show each message once.
        const errors = [...new Set([...(s.validationErrors ?? []), ...(t?.errors ?? [])])];
        const warnings = t?.warnings ?? [];

        return `
            <article class="card">
                <h2>${escapeHtml(title)}</h2>
                <div class="summary">${summary}</div>
                ${signatureDetails}
                ${trustSection}
                ${errors.length ? `<h3>Errors</h3><ul class="issues errors">${errors.map(m => `<li>${escapeHtml(m)}</li>`).join("")}</ul>` : ""}
                ${warnings.length ? `<h3>Warnings</h3><ul class="issues warnings">${warnings.map(m => `<li>${escapeHtml(m)}</li>`).join("")}</ul>` : ""}
            </article>`;
    }

    // ---------------------------------------------------------------------
    // Helpers.
    // ---------------------------------------------------------------------
    function details(rows) {
        return `<dl class="details">${rows
            .filter(([, value]) => value !== null && value !== undefined && value !== "")
            .map(([label, value]) => `<dt>${escapeHtml(label)}</dt><dd>${escapeHtml(String(value))}</dd>`)
            .join("")}</dl>`;
    }

    function badge(text, kind) {
        return `<span class="badge badge-${kind}">${escapeHtml(text)}</span>`;
    }

    function showMessage(text, kind) {
        message.hidden = !text;
        message.textContent = text;
        message.className = `message ${kind ?? ""}`;
    }

    function escapeHtml(value) {
        return String(value ?? "")
            .replaceAll("&", "&amp;")
            .replaceAll("<", "&lt;")
            .replaceAll(">", "&gt;")
            .replaceAll('"', "&quot;")
            .replaceAll("'", "&#39;");
    }
})();
