
(function () {
    "use strict";

    const STORAGE_KEY = "mdms-user-language";
    const DEFAULT_LANGUAGE = "en";

    const translations = {
        // Navigation and shared layout
        "Dashboard": "डैशबोर्ड",
        "Bills & Payments": "बिल और भुगतान",
        "Meter Data": "मीटर डेटा",
        "Alerts & Notifications": "अलर्ट और सूचनाएं",
        "Profile & Settings": "प्रोफ़ाइल और सेटिंग्स",
        "Profile": "प्रोफ़ाइल",
        "Sign out": "साइन आउट",
        "English": "अंग्रेज़ी",
        "Select language": "भाषा चुनें",
        "Switch theme": "थीम बदलें",
        "Close navigation": "नेविगेशन बंद करें",
        "Toggle sidebar": "साइडबार टॉगल करें",

        // Dashboard
        "CUSTOMER PORTAL": "ग्राहक पोर्टल",
        "Here's your electricity consumption and account overview.": "यहां आपकी बिजली खपत और खाते का विवरण दिया गया है।",
        "View My Meters": "मेरे मीटर देखें",
        "Total Meters": "कुल मीटर",
        "Registered meters": "पंजीकृत मीटर",
        "Latest Consumption": "नवीनतम खपत",
        "Latest recorded reading": "नवीनतम दर्ज रीडिंग",
        "Latest Daily Consumption": "नवीनतम दैनिक खपत",
        "No meter readings recorded yet": "अभी तक कोई मीटर रीडिंग दर्ज नहीं है",
        "Most recent reading:": "नवीनतम रीडिंग:",
        "View reading history": "रीडिंग इतिहास देखें",
        "Meter Number": "मीटर संख्या",
        "Billing Period": "बिलिंग अवधि",
        "Opening Reading": "प्रारंभिक रीडिंग",
        "Closing Reading": "अंतिम रीडिंग",
        "Tariff": "टैरिफ",
        "Not recorded": "दर्ज नहीं",
        "Outstanding Amount": "बकाया राशि",
        "unpaid bills": "अवैतनिक बिल",
        "Unread Notifications": "अपठित सूचनाएं",
        "Notifications awaiting review": "समीक्षा की प्रतीक्षा में सूचनाएं",
        "Consumption Trend": "खपत का रुझान",
        "Your electricity consumption over the selected period.": "चयनित अवधि में आपकी बिजली खपत।",
        "Today": "आज",
        "Last 7 Days": "पिछले 7 दिन",
        "This Month": "इस महीने",
        "This Year": "इस वर्ष",
        "Total Consumption": "कुल खपत",
        "Total Readings": "कुल रीडिंग",
        "Average per Reading": "प्रति रीडिंग औसत",
        "No consumption records available": "खपत का कोई रिकॉर्ड उपलब्ध नहीं है",
        "There are no recorded readings for the selected period.": "चयनित अवधि के लिए कोई रीडिंग दर्ज नहीं है।",
        "Billing Summary": "बिलिंग सारांश",
        "Your current billing and payment status.": "आपकी वर्तमान बिलिंग और भुगतान की स्थिति।",
        "Unpaid Bills": "अवैतनिक बिल",
        "Upcoming Due Date": "आगामी देय तिथि",
        "View Bills & Payments": "बिल और भुगतान देखें",
        "Recent Bills": "हाल के बिल",
        "Your latest billing records.": "आपके नवीनतम बिलिंग रिकॉर्ड।",
        "View All Bills": "सभी बिल देखें",
        "Billing Period": "बिलिंग अवधि",
        "Amount": "राशि",
        "Status": "स्थिति",
        "Action": "कार्रवाई",
        "View": "देखें",
        "No bills available": "कोई बिल उपलब्ध नहीं है",
        "Your billing records will appear here.": "आपके बिलिंग रिकॉर्ड यहां दिखाई देंगे।",
        "Quick Links": "त्वरित लिंक",
        "Access your account services.": "अपने खाते की सेवाओं तक पहुंचें।",
        "Explore your meter readings": "अपने मीटर रीडिंग देखें",
        "Review your billing history": "अपना बिलिंग इतिहास देखें",
        "Notifications": "सूचनाएं",
        "Customer notifications and high-consumption alerts": "ग्राहक सूचनाएं और उच्च-खपत अलर्ट",
        "Total notifications": "कुल सूचनाएं",
        "High-consumption alerts": "उच्च-खपत अलर्ट",
        "Unread notifications": "अपठित सूचनाएं",
        "Type": "प्रकार",
        "Title": "शीर्षक",
        "Message": "संदेश",
        "Meter Number": "मीटर नंबर",
        "Consumption": "खपत",
        "Threshold": "सीमा",
        "Created": "तिथि",
        "Created At": "निर्माण तिथि",
        "Read Status": "पठन स्थिति",
        "High Consumption": "उच्च खपत",
        "Bill": "बिल",
        "System": "सिस्टम",
        "Read": "पठित",
        "Unread": "अपठित",
        "Mark read": "पठित चिह्नित करें",
        "Mark all read": "सभी पठित चिह्नित करें",
        "Apply": "लागू करें",
        "No notifications or alerts found": "कोई सूचना या अलर्ट नहीं मिला",
        "No records match the current filters.": "वर्तमान फ़िल्टर से कोई रिकॉर्ड मेल नहीं खाता।",
        "Search title, message, or meter number...": "शीर्षक, संदेश या मीटर नंबर खोजें...",
        "Check your latest updates": "अपने नवीनतम अपडेट देखें",
        "My Profile": "मेरी प्रोफ़ाइल",
        "Manage your account settings": "अपने खाते की सेटिंग प्रबंधित करें",

        // Bill details
        "Bill Details": "बिल विवरण",
        "Back to Bills": "बिलों पर वापस जाएं",
        "Back to Bills & Payments": "बिल और भुगतान पर वापस जाएं",
        "Download Bill PDF": "बिल PDF डाउनलोड करें",
        "View your electricity billing information and consumption summary.": "अपने बिजली बिल की जानकारी और खपत का सारांश देखें।",
        "Unable to load bill details": "बिल विवरण लोड नहीं हो सका",
        "Return to Bills & Payments": "बिल और भुगतान पर वापस जाएं",
        "TOTAL BILL AMOUNT": "कुल बिल राशि",
        "Bill Number:": "बिल संख्या:",
        "Payment Status": "भुगतान की स्थिति",
        "Bill Issued On": "बिल जारी करने की तारीख",
        "Payment Due Date": "भुगतान की अंतिम तारीख",
        "Customer Information": "ग्राहक की जानकारी",
        "Account holder details": "खाताधारक का विवरण",
        "Customer Name": "ग्राहक का नाम",
        "Customer ID": "ग्राहक आईडी",
        "Billing Information": "बिलिंग जानकारी",
        "Bill generation details": "बिल बनाने का विवरण",
        "Bill Number": "बिल संख्या",
        "Bill ID": "बिल आईडी",
        "Issued Date": "जारी करने की तारीख",
        "Due Date": "देय तिथि",
        "Consumption Summary": "खपत का सारांश",
        "Electricity consumption for this billing period": "इस बिलिंग अवधि की बिजली खपत",
        "Total electricity consumed during the selected billing period.": "चयनित बिलिंग अवधि के दौरान कुल बिजली की खपत।",
        "BILL SUMMARY": "बिल का सारांश",
        "Total Amount": "कुल राशि",
        "Amount recorded for this billing period.": "इस बिलिंग अवधि के लिए दर्ज की गई राशि।",

        // Shared ContentPage
        "Billing history and balances": "बिलिंग इतिहास और बकाया राशि",
        "Download PDF report": "PDF रिपोर्ट डाउनलोड करें",
        "Download bill PDF": "बिल PDF डाउनलोड करें",
        "Export CSV": "CSV निर्यात करें",
        "Refresh": "रीफ़्रेश करें",
        "Your changes have been saved.": "आपके परिवर्तन सहेज दिए गए हैं।",
        "Unable to load live data": "लाइव डेटा लोड नहीं हो सका",
        "No data available": "कोई डेटा उपलब्ध नहीं है",
        "The API returned an empty result.": "API ने कोई डेटा वापस नहीं किया।",
        "Period": "अवधि",
        "Day": "दिन",
        "Week": "सप्ताह",
        "Month": "महीना",
        "Year": "वर्ष",
        "Start date": "प्रारंभ तिथि",
        "End date": "समाप्ति तिथि",
        "Zone ID": "ज़ोन आईडी",
        "All zones": "सभी ज़ोन",
        "Meter ID": "मीटर आईडी",
        "All meters": "सभी मीटर",
        "Apply report filters": "रिपोर्ट फ़िल्टर लागू करें",
        "No zones are available": "कोई ज़ोन उपलब्ध नहीं है",
        "Zones could not be found in the database. Add zone records before using the Zone Admin preview.": "डेटाबेस में ज़ोन नहीं मिले। Zone Admin preview का उपयोग करने से पहले ज़ोन रिकॉर्ड जोड़ें।",
        "Select a zone to continue": "जारी रखने के लिए ज़ोन चुनें",
        "Choose an available zone from the header to view its dashboard, customers, meters, alerts and settings.": "डैशबोर्ड, ग्राहक, मीटर, अलर्ट और सेटिंग्स देखने के लिए हेडर से उपलब्ध ज़ोन चुनें।",

        // Bills, meters, alerts and dynamic tables
        "Search": "खोजें",
        "Search this table...": "इस तालिका में खोजें...",
        "All": "सभी",
        "Add record": "रिकॉर्ड जोड़ें",
        "Actions": "कार्रवाइयां",
        "Edit": "संपादित करें",
        "Deactivate": "निष्क्रिय करें",
        "Activate": "सक्रिय करें",
        "Previous": "पिछला",
        "Next": "अगला",
        "No matching records": "कोई मेल खाता रिकॉर्ड नहीं मिला",
        "Enabled": "सक्षम",
        "Disabled": "अक्षम",
        "No records yet": "अभी तक कोई रिकॉर्ड नहीं है",
        "There is no data available for this view.": "इस दृश्य के लिए कोई डेटा उपलब्ध नहीं है।",
        "Invalid API response": "अमान्य API प्रतिक्रिया",
        "Close": "बंद करें",
        "Cancel": "रद्द करें",
        "Save": "सहेजें",
        "Add": "जोड़ें",
        "The change could not be saved.": "परिवर्तन सहेजा नहीं जा सका।",
        "The request could not reach the application. Try again.": "अनुरोध एप्लिकेशन तक नहीं पहुंच सका। पुनः प्रयास करें।",
        "Zone name": "ज़ोन का नाम",
        "Zone code": "ज़ोन कोड",
        "Region": "क्षेत्र",
        "Latitude": "अक्षांश",
        "Longitude": "देशांतर",
        "Customer number": "ग्राहक संख्या",
        "Full name": "पूरा नाम",
        "Email": "ईमेल",
        "Phone": "फ़ोन",
        "Address": "पता",
        "Serial number": "सीरियल नंबर",
        "Meter type": "मीटर का प्रकार",
        "Installed date": "स्थापना की तारीख",
        "The request failed": "अनुरोध विफल हुआ",

        // Chart and reports
        "Consumption (kWh)": "खपत (kWh)",
        "Reading Period": "रीडिंग अवधि",
        "Readings": "रीडिंग",
        "Consumption:": "खपत:",
        "Total consumption": "कुल खपत",
        "Meter readings": "मीटर रीडिंग",
        "Average per reading": "प्रति रीडिंग औसत",
        "Consumption by period": "अवधि के अनुसार खपत",
        "Zone locations": "ज़ोन के स्थान",
        "Customers": "ग्राहक",
        "Monthly consumption": "मासिक खपत",
        "Critical alerts": "गंभीर अलर्ट",
        "No zone coordinates are configured yet. Add latitude and longitude to the zone records to display map markers.": "अभी तक ज़ोन के निर्देशांक निर्धारित नहीं हैं। मानचित्र पर स्थान दिखाने के लिए ज़ोन रिकॉर्ड में अक्षांश और देशांतर जोड़ें।",

        // Profile and settings
        "Profile, password and notification preferences": "प्रोफ़ाइल, पासवर्ड और सूचना प्राथमिकताएं",
        "Personal information": "व्यक्तिगत जानकारी",
        "Keep your contact details up to date.": "अपनी संपर्क जानकारी अद्यतन रखें।",
        "Full name": "पूरा नाम",
        "Email address": "ईमेल पता",
        "Phone number": "फ़ोन नंबर",
        "Save profile": "प्रोफ़ाइल सहेजें",
        "Notification preferences": "सूचना प्राथमिकताएं",
        "Choose which account updates you receive.": "चुनें कि आप खाते से संबंधित कौन-से अपडेट प्राप्त करना चाहते हैं।",
        "Email notifications": "ईमेल सूचनाएं",
        "Receive important updates by email.": "महत्वपूर्ण अपडेट ईमेल द्वारा प्राप्त करें।",
        "SMS notifications": "SMS सूचनाएं",
        "SMS delivery depends on provider configuration.": "SMS वितरण सेवा प्रदाता के कॉन्फ़िगरेशन पर निर्भर करता है।",
        "Save preferences": "प्राथमिकताएं सहेजें",
        "Change password": "पासवर्ड बदलें",
        "Use at least 12 characters with mixed character types.": "अलग-अलग प्रकार के अक्षरों का उपयोग करके कम से कम 12 वर्णों का पासवर्ड रखें।",
        "Current password": "वर्तमान पासवर्ड",
        "New password": "नया पासवर्ड",
        "Confirm new password": "नए पासवर्ड की पुष्टि करें",
        "Update password": "पासवर्ड अपडेट करें",

        // Dynamic settings messages
        "Settings are unavailable": "सेटिंग्स उपलब्ध नहीं हैं",
        "The API did not return editable settings.": "API ने संपादन योग्य सेटिंग्स वापस नहीं कीं।",
        "Save settings": "सेटिंग्स सहेजें",
        "Zone settings": "ज़ोन सेटिंग्स",
        "Enterprise settings": "एंटरप्राइज़ सेटिंग्स"
    };

    const attributeNames = [
        "placeholder",
        "title",
        "aria-label",
        "data-bs-title"
    ];

    let observer = null;
    let currentLanguage = DEFAULT_LANGUAGE;
    let translationScheduled = false;

    function isEndUserPage() {
        return document.documentElement.dataset.userLanguageEnabled === "true";
    }

    function getSavedLanguage() {
        try {
            return localStorage.getItem(STORAGE_KEY) === "hi"
                ? "hi"
                : DEFAULT_LANGUAGE;
        } catch {
            return DEFAULT_LANGUAGE;
        }
    }

    function translateText(value) {
        if (currentLanguage !== "hi" || !value) {
            return value;
        }

        const trimmed = value.trim();

        if (!trimmed || !Object.prototype.hasOwnProperty.call(translations, trimmed)) {
            return value;
        }

        const leadingWhitespace = value.match(/^\s*/)?.[0] ?? "";
        const trailingWhitespace = value.match(/\s*$/)?.[0] ?? "";

        return leadingWhitespace +
            translations[trimmed] +
            trailingWhitespace;
    }

    function translateTextNodes(root) {
        if (currentLanguage !== "hi" || !root) {
            return;
        }

        const excludedTags = new Set([
            "SCRIPT",
            "STYLE",
            "NOSCRIPT",
            "TEXTAREA",
            "INPUT",
            "SELECT",
            "OPTION",
            "CODE",
            "PRE"
        ]);

        const walker = document.createTreeWalker(
            root,
            NodeFilter.SHOW_TEXT,
            {
                acceptNode(node) {
                    const parent = node.parentElement;

                    if (!parent || excludedTags.has(parent.tagName)) {
                        return NodeFilter.FILTER_REJECT;
                    }

                    if (
                        parent.closest(
                            "[data-no-translate], script, style, textarea, input, select, option, code, pre"
                        )
                    ) {
                        return NodeFilter.FILTER_REJECT;
                    }

                    return NodeFilter.FILTER_ACCEPT;
                }
            }
        );

        const nodes = [];

        while (walker.nextNode()) {
            nodes.push(walker.currentNode);
        }

        nodes.forEach((node) => {
            const translated = translateText(node.nodeValue);

            if (translated !== node.nodeValue) {
                node.nodeValue = translated;
            }
        });
    }

    function translateAttributes(root) {
        if (currentLanguage !== "hi" || !root) {
            return;
        }

        const elements = [];

        if (root.nodeType === Node.ELEMENT_NODE) {
            elements.push(root);
        }

        if (root.querySelectorAll) {
            elements.push(...root.querySelectorAll("*"));
        }

        elements.forEach((element) => {
            if (
                element.id === "userLanguageSelector" ||
                element.closest("[data-no-translate]")
            ) {
                return;
            }

            attributeNames.forEach((attribute) => {
                if (!element.hasAttribute(attribute)) {
                    return;
                }

                const original = element.getAttribute(attribute);
                const translated = translateText(original);

                if (translated !== original) {
                    element.setAttribute(attribute, translated);
                }
            });
        });
    }

    function translatePage() {
        if (!isEndUserPage()) {
            return;
        }

        document.documentElement.lang = currentLanguage;

        if (currentLanguage === "hi") {
            translateTextNodes(document.body);
            translateAttributes(document.body);
        }
    }

    function scheduleTranslation() {
        if (translationScheduled || currentLanguage !== "hi") {
            return;
        }

        translationScheduled = true;

        window.requestAnimationFrame(() => {
            translationScheduled = false;
            translateTextNodes(document.body);
            translateAttributes(document.body);
        });
    }

    function startObserver() {
        if (observer || !document.body) {
            return;
        }

        observer = new MutationObserver((mutations) => {
            if (currentLanguage !== "hi") {
                return;
            }

            const shouldTranslate = mutations.some((mutation) =>
                mutation.type === "childList" ||
                mutation.type === "characterData" ||
                (
                    mutation.type === "attributes" &&
                    attributeNames.includes(mutation.attributeName)
                )
            );

            if (shouldTranslate) {
                scheduleTranslation();
            }
        });

        observer.observe(document.body, {
            childList: true,
            subtree: true,
            characterData: true,
            attributes: true,
            attributeFilter: attributeNames
        });
    }

    function initializeLanguageSelector() {
        const selector = document.getElementById("userLanguageSelector");

        if (!selector || !isEndUserPage()) {
            return;
        }

        selector.value = currentLanguage;

        selector.addEventListener("change", function () {
            const selectedLanguage = this.value === "hi" ? "hi" : "en";

            try {
                localStorage.setItem(STORAGE_KEY, selectedLanguage);
            } catch {
                // Continue with the current page if storage is unavailable.
            }

            currentLanguage = selectedLanguage;

            // Reloading restores the original English text reliably.
            // The selected language remains saved for the next page load.
            window.location.reload();
        });
    }

    function initialize() {
        if (!isEndUserPage()) {
            return;
        }

        currentLanguage = getSavedLanguage();

        initializeLanguageSelector();
        translatePage();
        startObserver();
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initialize);
    } else {
        initialize();
    }

    window.mdmsTranslate = function (value) {
        if (currentLanguage !== "hi") {
            return value;
        }

        return translations[value] ?? value;
    };

    window.mdmsGetLanguage = function () {
        return currentLanguage;
    };
})();
