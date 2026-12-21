// Small helpers called from Blazor through JS interop.
window.templateApp = {
    // Submit a real HTML form POST from an interactive component. Used for sign-in and sign-out:
    // a cookie can only be set on an HTTP response, never over the Blazor circuit's WebSocket.
    submitForm: function (url, fields) {
        const form = document.createElement("form");
        form.method = "post";
        form.action = url;
        form.style.display = "none";
        for (const [name, value] of Object.entries(fields || {})) {
            if (value === null || value === undefined) continue;
            const input = document.createElement("input");
            input.type = "hidden";
            input.name = name;
            input.value = value;
            form.appendChild(input);
        }
        document.body.appendChild(form);
        form.submit();
    }
};
