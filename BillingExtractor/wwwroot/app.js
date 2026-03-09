(function () {
    const h = React.createElement;
    const root = ReactDOM.createRoot(document.getElementById("root"));

    async function parseResponseJsonSafe(response) {
        const payload = await response.text();
        if (!payload || !payload.trim()) {
            return null;
        }

        try {
            return JSON.parse(payload);
        } catch (_error) {
            return null;
        }
    }

    function resolveErrorMessage(response, data, fallbackMessage) {
        if (data && typeof data === "object") {
            if (data.error) {
                return data.error;
            }

            if (data.title) {
                return data.title;
            }

            if (data.detail) {
                return data.detail;
            }
        }

        if (response && response.status) {
            return fallbackMessage + " (HTTP " + response.status + ")";
        }

        return fallbackMessage;
    }

    function currency(value) {
        return new Intl.NumberFormat("en-US", {
            style: "currency",
            currency: "USD"
        }).format(Number(value || 0));
    }

    function DuplicateModal(props) {
        return h("div", { className: "modal-backdrop", key: "backdrop" },
            h("div", { className: "modal", role: "dialog", "aria-modal": "true", key: "modal" }, [
                h("h2", { key: "title" }, "Duplicate Receipt Detected"),
                h("p", { key: "body" },
                    "This invoice has already been processed. Your receipt is duplicated and will not be accepted again."),
                h("button", {
                    className: "primary-button",
                    onClick: props.onClose,
                    key: "close"
                }, "Dismiss")
            ])
        );
    }

    function App() {
        const [files, setFiles] = React.useState([]);
        const [currentInvoice, setCurrentInvoice] = React.useState(null);
        const [history, setHistory] = React.useState([]);
        const [error, setError] = React.useState("");
        const [isSubmitting, setIsSubmitting] = React.useState(false);
        const [showDuplicateModal, setShowDuplicateModal] = React.useState(false);

        React.useEffect(function () {
            loadHistory();
        }, []);

        async function loadHistory() {
            try {
                const response = await fetch("/api/invoices");
                const data = await parseResponseJsonSafe(response);
                if (!response.ok) {
                    throw new Error(resolveErrorMessage(response, data, "Unable to load invoice history."));
                }

                setHistory(Array.isArray(data) ? data : []);
            } catch (historyError) {
                setError(historyError && historyError.message
                    ? historyError.message
                    : "Unable to load invoice history.");
            }
        }

        async function onSubmit(event) {
            event.preventDefault();
            if (!files.length) {
                setError("Select at least one invoice image first.");
                return;
            }

            setError("");
            setIsSubmitting(true);

            try {
                const formData = new FormData();
                files.forEach(function (file) {
                    formData.append("files", file);
                });

                const response = await fetch("/api/invoices/extract", {
                    method: "POST",
                    body: formData
                });

                const data = await parseResponseJsonSafe(response);
                if (!response.ok) {
                    throw new Error(resolveErrorMessage(response, data, "Upload failed."));
                }

                if (!data || typeof data !== "object") {
                    throw new Error("Upload failed: server returned an empty response.");
                }

                setCurrentInvoice(data);
                setFiles([]);
                document.getElementById("invoice-file").value = "";
                await loadHistory();

                if (data.duplicateOfInvoiceId) {
                    setShowDuplicateModal(true);
                }
            } catch (uploadError) {
                setError(uploadError && uploadError.message
                    ? uploadError.message
                    : "Upload failed.");
            } finally {
                setIsSubmitting(false);
            }
        }

        return h("div", { className: "page-shell" }, [
            showDuplicateModal
                ? h(DuplicateModal, { onClose: function () { setShowDuplicateModal(false); }, key: "dup-modal" })
                : null,
            h("header", { className: "hero", key: "hero" }, [
                h("p", { className: "eyebrow", key: "eyebrow" }, "LLM-powered invoice ingestion"),
                h("h1", { key: "title" }, "Billing Extractor"),
                h("p", { className: "subtitle", key: "subtitle" },
                    "Upload one or more supplier invoice images, extract structured billing data, and flag duplicates or amount mismatches.")
            ]),
            h("main", { className: "layout", key: "layout" }, [
                h("section", { className: "panel", key: "upload" }, [
                    h("h2", { key: "upload-title" }, "Upload Invoice"),
                    h("form", { onSubmit: onSubmit, key: "form" }, [
                        h("label", { className: "file-input", htmlFor: "invoice-file", key: "label" }, [
                            h("span", { key: "label-text" }, files.length
                                ? files.map(function (file) { return file.name; }).join(", ")
                                : "Choose one or more PNG/JPG images"),
                            h("input", {
                                id: "invoice-file",
                                type: "file",
                                accept: ".png,.jpg,.jpeg,image/png,image/jpeg",
                                multiple: true,
                                onChange: function (event) {
                                    setFiles(Array.from(event.target.files || []));
                                },
                                key: "input"
                            })
                        ]),
                        h("button", {
                            type: "submit",
                            disabled: isSubmitting,
                            className: "primary-button",
                            key: "button"
                        }, isSubmitting ? "Extracting..." : "Extract Invoice")
                    ]),
                    error ? h("p", { className: "error", key: "error" }, error) : null
                ]),
                h("section", { className: "panel", key: "result" }, [
                    h("h2", { key: "result-title" }, "Latest Result"),
                    currentInvoice
                        ? h(ResultCard, { invoice: currentInvoice, key: "result-card" })
                        : h("p", { className: "empty-state", key: "empty" }, "No invoice processed yet.")
                ]),
                h("section", { className: "panel panel-wide", key: "history" }, [
                    h("div", { className: "history-header", key: "history-header" }, [
                        h("h2", { key: "history-title" }, "Processed Invoices"),
                        h("span", { className: "history-count", key: "history-count" }, String(history.length))
                    ]),
                    history.length
                        ? h("div", { className: "history-list", key: "history-list" },
                            history.map(function (invoice) {
                                return h(ResultCard, { invoice: invoice, compact: true, key: invoice.id });
                            }))
                        : h("p", { className: "empty-state", key: "history-empty" }, "Stored invoices will appear here.")
                ])
            ])
        ]);
    }

    function ResultCard(props) {
        const invoice = props.invoice;
        const warnings = invoice.validationWarnings || [];
        const lineItems = invoice.lineItems || [];

        return h("article", { className: props.compact ? "result-card compact" : "result-card" }, [
            h("div", { className: "result-grid", key: "summary" }, [
                renderField("Invoice #", invoice.invoiceNumber),
                renderField("Date", invoice.invoiceDate),
                renderField("Vendor", invoice.vendorName),
                renderField("Total", currency(invoice.totalAmount)),
                renderField("Line Sum", currency(invoice.computedLineItemTotal)),
                renderField("Processed", new Date(invoice.processedAtUtc).toLocaleString())
            ]),
            warnings.length
                ? h("ul", { className: "warning-list", key: "warnings" },
                    warnings.map(function (warning, index) {
                        return h("li", { key: index }, warning);
                    }))
                : h("p", { className: "success-note", key: "success" }, "No validation warnings."),
            h("table", { className: "line-items", key: "table" }, [
                h("thead", { key: "thead" },
                    h("tr", {}, [
                        h("th", { key: "description" }, "Description"),
                        h("th", { key: "quantity" }, "Qty"),
                        h("th", { key: "unitPrice" }, "Unit Price"),
                        h("th", { key: "lineTotal" }, "Line Total")
                    ])),
                h("tbody", { key: "tbody" },
                    lineItems.length
                        ? lineItems.map(function (item, index) {
                            return h("tr", { key: index }, [
                                h("td", { key: "d" + index }, item.description),
                                h("td", { key: "q" + index }, String(item.quantity)),
                                h("td", { key: "u" + index }, currency(item.unitPrice)),
                                h("td", { key: "l" + index }, currency(item.lineTotal))
                            ]);
                        })
                        : [h("tr", { key: "empty-row" }, [
                            h("td", { colSpan: 4, className: "empty-row", key: "empty-cell" }, "No line items detected.")
                        ])])
            ])
        ]);
    }

    function renderField(label, value) {
        return h("div", { className: "field", key: label }, [
            h("span", { className: "field-label", key: label + "-label" }, label),
            h("strong", { key: label + "-value" }, value || "-")
        ]);
    }

    root.render(h(App));
}());
