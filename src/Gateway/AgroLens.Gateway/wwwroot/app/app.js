/**
 * AgroLens - OAuth 2.0 PKCE Client (pure JavaScript, no libraries)
 * 
 * Implements Authorization Code flow with PKCE S256 using crypto.subtle.
 * Tokens stored in memory; sessionStorage stores only code_verifier and state.
 */

(function() {
    'use strict';

    // Configuration
    const KEYCLOAK_URL = 'http://localhost:8180';
    const REALM = 'agrolens';
    const CLIENT_ID = 'agrolens-web';
    const REDIRECT_URI = 'http://localhost:5000/app/';
    const SCOPES = 'openid profile email';
    const GATEWAY_URL = 'http://localhost:5000';

    // Token storage (memory)
    let accessToken = null;
    let refreshToken = null;
    let tokenExpiry = null;
    let idToken = null;

    // UI elements
    const btnLogin = document.getElementById('btn-login');
    const btnLogout = document.getElementById('btn-logout');
    const btnRefresh = document.getElementById('btn-refresh');
    const btnMe = document.getElementById('btn-me');
    const btnImages = document.getElementById('btn-images');
    const authStatus = document.getElementById('auth-status');
    const apiStatus = document.getElementById('api-status');
    const tokenPayload = document.getElementById('token-payload');
    const tokenStatus = document.getElementById('token-status');
    const httpResponse = document.getElementById('http-response');
    const periodForm = document.getElementById('period-form');
    const periodFrom = document.getElementById('period-from');
    const periodTo = document.getElementById('period-to');
    const btnTimeline = document.getElementById('btn-timeline');
    const timelineStatus = document.getElementById('timeline-status');
    const timelineSources = document.getElementById('timeline-sources');
    const temperatureChart = document.getElementById('temperature-chart');
    const temperatureRows = document.getElementById('temperature-rows');
    const imageCards = document.getElementById('image-cards');
    const uploadSection = document.getElementById('upload-section');
    const uploadForm = document.getElementById('upload-form');
    const uploadFile = document.getElementById('upload-file');
    const uploadCapturedAt = document.getElementById('upload-captured-at');
    const uploadStatus = document.getElementById('upload-status');

    /**
     * PKCE helper functions using crypto.subtle
     */
    const pkce = {
        /**
         * Generate a random string for code_verifier
         */
        generateVerifier: async function(length = 43) {
            const chars = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~';
            let result = '';
            const randomValues = new Uint8Array(length);
            crypto.getRandomValues(randomValues);
            for (let i = 0; i < length; i++) {
                result += chars[randomValues[i] % chars.length];
            }
            return result;
        },

        /**
         * Generate SHA-256 hash of the input
         */
        sha256: async function(data) {
            const encoder = new TextEncoder();
            const hashBuffer = await crypto.subtle.digest('SHA-256', encoder.encode(data));
            return hashBuffer;
        },

        /**
         * Base64URL encode (no padding, no +/, use -_)
         */
        base64UrlEncode: function(buffer) {
            const bytes = new Uint8Array(buffer);
            let binary = '';
            for (let i = 0; i < bytes.length; i++) {
                binary += String.fromCharCode(bytes[i]);
            }
            return btoa(binary)
                .replace(/\+/g, '-')
                .replace(/\//g, '_')
                .replace(/=/g, '');
        },

        /**
         * Generate code_challenge from verifier using S256
         */
        generateChallenge: async function(verifier) {
            const hashBuffer = await this.sha256(verifier);
            return this.base64UrlEncode(hashBuffer);
        }
    };

    /**
     * State management for CSRF protection
     */
    const stateManager = {
        generate: async function() {
            const state = await pkce.generateVerifier(32);
            sessionStorage.setItem('oauth_state', state);
            return state;
        },

        validate: function(receivedState) {
            const savedState = sessionStorage.getItem('oauth_state');
            if (!savedState || receivedState !== savedState) {
                throw new Error('State mismatch - possible CSRF attack');
            }
            sessionStorage.removeItem('oauth_state');
            return true;
        }
    };

    /**
     * Parse JWT payload without verification (for display only)
     */
    function parseJwtPayload(token) {
        try {
            const parts = token.split('.');
            if (parts.length !== 3) return null;
            const payload = parts[1];
            // Base64URL decode
            let base64 = payload.replace(/-/g, '+').replace(/_/g, '/');
            const padLength = (4 - base64.length % 4) % 4;
            base64 += '='.repeat(padLength);
            const json = atob(base64);
            return JSON.parse(json);
        } catch (e) {
            return null;
        }
    }

    /**
     * Update UI based on authentication state
     */
    function updateAuthState() {
        const isAuthenticated = !!accessToken;
        
        btnLogin.disabled = isAuthenticated;
        btnLogout.disabled = !isAuthenticated;
        btnRefresh.disabled = !refreshToken || !isAuthenticated;
        btnMe.disabled = !isAuthenticated;
        btnImages.disabled = !isAuthenticated;
        btnTimeline.disabled = !isAuthenticated;
        uploadSection.hidden = !hasRole('uploader');

        if (isAuthenticated) {
            authStatus.textContent = 'Authenticated';
            updateTokenDisplay();
        } else {
            authStatus.textContent = 'Not authenticated';
            tokenPayload.textContent = '-- not authenticated --';
            tokenStatus.textContent = '';
        }
    }

    function hasRole(role) {
        const payload = accessToken ? parseJwtPayload(accessToken) : null;
        return Array.isArray(payload?.roles) && payload.roles.includes(role);
    }

    /**
     * Display decoded token payload
     */
    function updateTokenDisplay() {
        if (accessToken) {
            const payload = parseJwtPayload(accessToken);
            if (payload) {
                tokenPayload.textContent = JSON.stringify(payload, null, 2);
                // Calculate remaining time
                if (payload.exp) {
                    const now = Math.floor(Date.now() / 1000);
                    const remaining = payload.exp - now;
                    if (remaining > 0) {
                        tokenStatus.textContent = `Expires in ${remaining}s`;
                    } else {
                        tokenStatus.textContent = 'Token expired';
                    }
                }
            }
        }
    }

    /**
     * Display HTTP response in UI
     */
    function displayResponse(status, data) {
        const statusText = status ? `HTTP ${status}` : 'Request';
        const display = data !== undefined 
            ? `${statusText}\n\n${JSON.stringify(data, null, 2)}`
            : statusText;
        httpResponse.textContent = display;
    }

    /**
     * Make authenticated API request
     */
    async function apiRequest(endpoint, options = {}) {
        const headers = {
            'Accept': 'application/json',
            ...options.headers
        };

        if (accessToken) {
            headers['Authorization'] = `Bearer ${accessToken}`;
        }

        try {
            const response = await fetch(`${GATEWAY_URL}${endpoint}`, {
                ...options,
                headers
            });

            apiStatus.textContent = `GET ${endpoint} - ${response.status}`;

            if (response.status === 401 && refreshToken) {
                // Token might be expired, try refresh
                await refreshAccessToken();
                // Retry request
                return apiRequest(endpoint, options);
            }

            let data = null;
            const contentType = response.headers.get('content-type');
            if (contentType && contentType.includes('application/json')) {
                data = await response.json();
            } else {
                data = await response.text();
            }

            displayResponse(response.status, data);
            return { ok: response.ok, status: response.status, data };
        } catch (error) {
            apiStatus.textContent = `GET ${endpoint} - Error`;
            displayResponse(null, { error: error.message });
            throw error;
        }
    }

    /**
     * Initiate OAuth 2.0 Authorization Code flow with PKCE
     */
    async function login() {
        try {
            // Generate PKCE values
            const codeVerifier = await pkce.generateVerifier();
            const codeChallenge = await pkce.generateChallenge(codeVerifier);
            const state = await stateManager.generate();

            // Store code_verifier for token exchange
            sessionStorage.setItem('oauth_code_verifier', codeVerifier);

            // Build authorization URL
            const params = new URLSearchParams({
                client_id: CLIENT_ID,
                redirect_uri: REDIRECT_URI,
                response_type: 'code',
                scope: SCOPES,
                code_challenge: codeChallenge,
                code_challenge_method: 'S256',
                state: state
            });

            const authUrl = `${KEYCLOAK_URL}/realms/${REALM}/protocol/openid-connect/auth?${params}`;

            // Redirect to Keycloak
            window.location.href = authUrl;
        } catch (error) {
            console.error('Login error:', error);
            displayResponse(null, { error: error.message });
        }
    }

    /**
     * Exchange authorization code for tokens
     */
    async function handleCallback() {
        const params = new URLSearchParams(window.location.search);
        const code = params.get('code');
        const state = params.get('state');
        const error = params.get('error');

        if (error) {
            displayResponse(null, { error: `OAuth error: ${error}`, description: params.get('error_description') });
            return false;
        }

        if (!code) return false;

        try {
            // Validate state
            stateManager.validate(state);

            // Get stored code_verifier
            const codeVerifier = sessionStorage.getItem('oauth_code_verifier');
            if (!codeVerifier) {
                throw new Error('Code verifier not found in session storage');
            }

            // Exchange code for tokens
            const tokenParams = new URLSearchParams({
                grant_type: 'authorization_code',
                client_id: CLIENT_ID,
                code: code,
                redirect_uri: REDIRECT_URI,
                code_verifier: codeVerifier
            });

            const response = await fetch(`${KEYCLOAK_URL}/realms/${REALM}/protocol/openid-connect/token`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/x-www-form-urlencoded'
                },
                body: tokenParams
            });

            if (!response.ok) {
                const errorData = await response.json();
                throw new Error(errorData.error_description || errorData.error || 'Token exchange failed');
            }

            const tokens = await response.json();

            // Store tokens in memory
            accessToken = tokens.access_token;
            refreshToken = tokens.refresh_token;
            idToken = tokens.id_token;

            // Clean up session storage
            sessionStorage.removeItem('oauth_code_verifier');
            sessionStorage.removeItem('oauth_state');

            // Clear URL
            window.history.replaceState({}, document.title, window.location.pathname);

            updateAuthState();
            apiStatus.textContent = 'Login successful';
            return true;
        } catch (error) {
            console.error('Token exchange error:', error);
            displayResponse(null, { error: error.message });
            return false;
        }
    }

    /**
     * Refresh access token using refresh token
     */
    async function refreshAccessToken() {
        if (!refreshToken) {
            throw new Error('No refresh token available');
        }

        try {
            const params = new URLSearchParams({
                grant_type: 'refresh_token',
                client_id: CLIENT_ID,
                refresh_token: refreshToken
            });

            const response = await fetch(`${KEYCLOAK_URL}/realms/${REALM}/protocol/openid-connect/token`, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/x-www-form-urlencoded'
                },
                body: params
            });

            if (!response.ok) {
                // Refresh failed - user needs to login again
                logout();
                throw new Error('Token refresh failed - please login again');
            }

            const tokens = await response.json();

            accessToken = tokens.access_token;
            refreshToken = tokens.refresh_token || refreshToken;
            idToken = tokens.id_token || idToken;

            updateAuthState();
            apiStatus.textContent = 'Token refreshed';
            return true;
        } catch (error) {
            console.error('Refresh error:', error);
            throw error;
        }
    }

    /**
     * Logout - call Keycloak end_session endpoint
     */
    async function logout() {
        try {
            // Build logout URL
            const params = new URLSearchParams({
                client_id: CLIENT_ID,
                post_logout_redirect_uri: REDIRECT_URI
            });

            // Clear memory storage
            accessToken = null;
            refreshToken = null;
            idToken = null;
            tokenExpiry = null;

            updateAuthState();
            apiStatus.textContent = 'Logged out';

            // If we have an id_token, include it for proper logout
            if (idToken) {
                params.set('id_token_hint', idToken);
                idToken = null;
            }

            // Redirect to Keycloak logout
            const logoutUrl = `${KEYCLOAK_URL}/realms/${REALM}/protocol/openid-connect/logout?${params}`;
            window.location.href = logoutUrl;
        } catch (error) {
            console.error('Logout error:', error);
        }
    }

    /**
     * Monitoring query: period form, temperature table and chart, image cards.
     * Brazil abolished DST in 2019, so America/Sao_Paulo is a fixed UTC-03:00 offset.
     */
    const SAO_PAULO_OFFSET = '-03:00';
    const POLL_INTERVAL_MS = 5000;
    const POLL_WINDOW_MS = 120000;
    const FINAL_STATUSES = ['Completed', 'Failed'];
    const spDisplayFormat = new Intl.DateTimeFormat('en-GB', {
        timeZone: 'America/Sao_Paulo',
        year: 'numeric', month: '2-digit', day: '2-digit',
        hour: '2-digit', minute: '2-digit', second: '2-digit',
        hourCycle: 'h23'
    });
    const spInputFormat = new Intl.DateTimeFormat('en-CA', {
        timeZone: 'America/Sao_Paulo',
        year: 'numeric', month: '2-digit', day: '2-digit',
        hour: '2-digit', minute: '2-digit',
        hourCycle: 'h23'
    });

    const monitoring = {
        pollTimer: null,
        pollDeadline: 0,
        lastQuery: null,
        blobUrls: new Map(),
        details: new Map()
    };

    function el(tag, attrs = {}, children = []) {
        const node = document.createElement(tag);
        for (const [name, value] of Object.entries(attrs)) {
            node.setAttribute(name, value);
        }
        node.append(...[].concat(children));
        return node;
    }

    function createSvgElement(tag, attrs = {}) {
        const node = document.createElementNS('http://www.w3.org/2000/svg', tag);
        for (const [name, value] of Object.entries(attrs)) {
            node.setAttribute(name, value);
        }
        return node;
    }

    function bearerHeaders() {
        return { Authorization: `Bearer ${accessToken}` };
    }

    function formatSaoPaulo(isoTimestamp) {
        return spDisplayFormat.format(new Date(isoTimestamp));
    }

    function toSaoPauloInputValue(date) {
        const parts = Object.fromEntries(
            spInputFormat.formatToParts(date).map(part => [part.type, part.value]));
        return `${parts.year}-${parts.month}-${parts.day}T${parts.hour}:${parts.minute}`;
    }

    function saoPauloInputToIso(inputValue) {
        const date = new Date(`${inputValue}:00${SAO_PAULO_OFFSET}`);
        return Number.isNaN(date.getTime()) ? null : date.toISOString();
    }

    function fillDefaultPeriod() {
        const now = new Date();
        periodTo.value = toSaoPauloInputValue(now);
        periodFrom.value = toSaoPauloInputValue(new Date(now.getTime() - 60 * 60 * 1000));
    }

    function setTimelineStatus(message, isError = false) {
        timelineStatus.textContent = message;
        timelineStatus.classList.toggle('error', isError);
    }

    function describeFailure(status, data) {
        const detail = data && typeof data === 'object' ? (data.detail || data.title) : null;
        return `HTTP ${status}${detail ? `: ${detail}` : ''}`;
    }

    function describeNearest(match) {
        if (!match) return 'No reading within tolerance';
        return `${Number(match.reading.value).toFixed(1)} °C (Δ ${match.deltaSeconds} s)`;
    }

    function describeDetections(detections) {
        if (detections.length === 0) return 'None';
        return detections
            .map(d => `${d.className} (${Math.round(d.confidence * 100)}%)`)
            .join(', ');
    }

    function describeOcr(ocr) {
        if (!ocr) return 'None';
        return ocr.text || '(empty)';
    }

    function renderTemperatures(points) {
        temperatureRows.replaceChildren(...points.map(point => el('tr', {}, [
            el('td', {}, formatSaoPaulo(point.timestamp)),
            el('td', {}, Number(point.value).toFixed(1)),
            el('td', {}, point.sensor ?? '-')
        ])));
        renderChart(points);
    }

    function renderChart(points) {
        temperatureChart.replaceChildren();
        if (points.length === 0) return;

        const width = 600;
        const height = 180;
        const pad = 20;
        const times = points.map(point => Date.parse(point.timestamp));
        const values = points.map(point => point.value);
        const minT = Math.min(...times);
        const maxT = Math.max(...times);
        const minV = Math.min(...values);
        const maxV = Math.max(...values);

        const x = t => maxT === minT
            ? width / 2
            : pad + ((t - minT) / (maxT - minT)) * (width - 2 * pad);
        const y = v => maxV === minV
            ? height / 2
            : height - pad - ((v - minV) / (maxV - minV)) * (height - 2 * pad);
        const coords = points.map((point, i) => ({ x: x(times[i]), y: y(point.value) }));

        temperatureChart.append(createSvgElement('polyline', {
            points: coords.map(c => `${c.x},${c.y}`).join(' '),
            fill: 'none',
            stroke: '#0066cc',
            'stroke-width': 2
        }));
        for (const c of coords) {
            temperatureChart.append(createSvgElement('circle', { cx: c.x, cy: c.y, r: 3, fill: '#0066cc' }));
        }

        const label = createSvgElement('text', { x: pad, y: 14, 'font-size': 12 });
        label.textContent = `${minV.toFixed(1)} to ${maxV.toFixed(1)} °C`;
        temperatureChart.append(label);
    }

    function paintDetections(overlay, img, detections) {
        overlay.replaceChildren();
        if (!img.naturalWidth) return;
        overlay.setAttribute('viewBox', `0 0 ${img.naturalWidth} ${img.naturalHeight}`);
        for (const d of detections) {
            const box = createSvgElement('rect', {
                x: d.x, y: d.y, width: d.width, height: d.height,
                fill: 'none', stroke: '#00c853', 'stroke-width': 3
            });
            const label = createSvgElement('text', {
                x: d.x + 4, y: d.y + 18, fill: '#00c853', 'font-size': 18
            });
            label.textContent = d.className;
            overlay.append(box, label);
        }
    }

    async function fetchImageBlobUrl(image) {
        if (!monitoring.blobUrls.has(image.id)) {
            const response = await fetch(`${GATEWAY_URL}${image.contentUrl}`, { headers: bearerHeaders() });
            if (!response.ok) throw new Error(`image content HTTP ${response.status}`);
            monitoring.blobUrls.set(image.id, URL.createObjectURL(await response.blob()));
        }
        return monitoring.blobUrls.get(image.id);
    }

    async function fetchImageDetails(image) {
        const cached = monitoring.details.get(image.id);
        if (cached && cached.status === image.status) return cached.data;

        const response = await fetch(`${GATEWAY_URL}/images/v1/images/${image.id}`, {
            headers: { Accept: 'application/json', ...bearerHeaders() }
        });
        if (!response.ok) throw new Error(`image details HTTP ${response.status}`);
        const data = await response.json();
        monitoring.details.set(image.id, { status: image.status, data });
        return data;
    }

    function createImageCard(image) {
        const img = el('img', { alt: `Photo captured at ${formatSaoPaulo(image.capturedAt)}` });
        const overlay = createSvgElement('svg');
        const statusCell = el('dd', {}, image.status);
        const detectionsCell = el('dd', {}, 'Loading...');
        const ocrCell = el('dd', {}, 'Loading...');

        const card = el('article', { class: 'card' }, [
            el('div', { class: 'card-image' }, [img, overlay]),
            el('dl', {}, [
                el('dt', {}, 'Captured at (SP)'),
                el('dd', {}, formatSaoPaulo(image.capturedAt)),
                el('dt', {}, 'Status'),
                statusCell,
                el('dt', {}, 'Nearest temperature'),
                el('dd', {}, describeNearest(image.nearestReading)),
                el('dt', {}, 'Detections'),
                detectionsCell,
                el('dt', {}, 'OCR text'),
                ocrCell
            ])
        ]);

        hydrateImageCard(image, { img, overlay, statusCell, detectionsCell, ocrCell });
        return card;
    }

    async function hydrateImageCard(image, view) {
        try {
            const [src, details] = await Promise.all([
                fetchImageBlobUrl(image),
                fetchImageDetails(image)
            ]);

            view.img.addEventListener('load', () =>
                paintDetections(view.overlay, view.img, details.detections));
            view.img.src = src;

            view.statusCell.textContent = details.processingError
                ? `${details.status}: ${details.processingError}`
                : details.status;
            view.detectionsCell.textContent = describeDetections(details.detections);
            view.ocrCell.textContent = describeOcr(details.ocr);
        } catch (error) {
            console.error('Image card error:', error);
            view.detectionsCell.textContent = `Unavailable: ${error.message}`;
            view.ocrCell.textContent = 'Unavailable';
        }
    }

    function renderImageCards(items) {
        const wanted = new Set(items.map(item => item.image.id));
        for (const [id, url] of monitoring.blobUrls) {
            if (!wanted.has(id)) {
                URL.revokeObjectURL(url);
                monitoring.blobUrls.delete(id);
            }
        }
        for (const id of monitoring.details.keys()) {
            if (!wanted.has(id)) monitoring.details.delete(id);
        }
        imageCards.replaceChildren(...items.map(item => createImageCard({
            ...item.image,
            nearestReading: item.nearestReading
        })));
    }

    function stopPolling() {
        clearTimeout(monitoring.pollTimer);
        monitoring.pollTimer = null;
    }

    function scheduleNextPoll(items) {
        const hasPending = items.some(item => !FINAL_STATUSES.includes(item.image.status));
        if (!hasPending) return;

        if (Date.now() >= monitoring.pollDeadline) {
            setTimelineStatus(`${timelineStatus.textContent} Images still processing after 2 min; query again to refresh.`);
            return;
        }
        monitoring.pollTimer = setTimeout(loadTimeline, POLL_INTERVAL_MS);
    }

    async function loadTimeline() {
        if (!monitoring.lastQuery) return;
        const { from, to } = monitoring.lastQuery;

        try {
            const query = new URLSearchParams({ from, to });
            const result = await apiRequest(`/monitoring/v1/timeline?${query}`);
            if (!result.ok) {
                setTimelineStatus(describeFailure(result.status, result.data), true);
                return;
            }

            const data = result.data;
            const truncated = data.imagesTruncated ? ' Only the first images of the period are shown.' : '';
            setTimelineStatus(`${data.temperatures.length} readings, ${data.images.length} images.${truncated}`);
            timelineSources.textContent = `Sources: climate ${data.sources.climate}, images ${data.sources.images}`;
            renderTemperatures(data.temperatures);
            renderImageCards(data.images);
            scheduleNextPoll(data.images);
        } catch (error) {
            setTimelineStatus(`Request failed: ${error.message}`, true);
        }
    }

    function queryTimeline(event) {
        event.preventDefault();
        const from = saoPauloInputToIso(periodFrom.value);
        const to = saoPauloInputToIso(periodTo.value);
        if (!from || !to) {
            setTimelineStatus('Enter a valid period.', true);
            return;
        }

        stopPolling();
        monitoring.lastQuery = { from, to };
        monitoring.pollDeadline = Date.now() + POLL_WINDOW_MS;
        loadTimeline();
    }

    function prefillCapturedAt() {
        const file = uploadFile.files[0];
        if (file) uploadCapturedAt.value = toSaoPauloInputValue(new Date(file.lastModified));
    }

    async function submitUpload(event) {
        event.preventDefault();
        const file = uploadFile.files[0];
        if (!file) {
            uploadStatus.textContent = 'Choose a file first.';
            return;
        }

        const formData = new FormData();
        formData.append('file', file);
        const capturedAt = saoPauloInputToIso(uploadCapturedAt.value);
        if (capturedAt) formData.append('capturedAt', capturedAt);

        uploadStatus.textContent = 'Uploading...';
        uploadStatus.classList.remove('error');
        try {
            const response = await fetch(`${GATEWAY_URL}/images/v1/images`, {
                method: 'POST',
                headers: { Accept: 'application/json', ...bearerHeaders() },
                body: formData
            });
            const data = await response.json().catch(() => null);
            displayResponse(response.status, data);

            uploadStatus.classList.toggle('error', !response.ok);
            uploadStatus.textContent = response.ok
                ? `Upload accepted: HTTP ${response.status}`
                : describeFailure(response.status, data);
        } catch (error) {
            uploadStatus.classList.add('error');
            uploadStatus.textContent = `Upload failed: ${error.message}`;
        }
    }

    /**
     * Initialize event handlers
     */
    function initEventHandlers() {
        btnLogin.addEventListener('click', login);
        btnLogout.addEventListener('click', logout);
        btnRefresh.addEventListener('click', () => refreshAccessToken().catch(() => {}));
        btnMe.addEventListener('click', () => apiRequest('/me'));
        btnImages.addEventListener('click', () => apiRequest('/images/v1/images'));
        periodForm.addEventListener('submit', queryTimeline);
        uploadFile.addEventListener('change', prefillCapturedAt);
        uploadForm.addEventListener('submit', submitUpload);
    }

    /**
     * Initialize the application
     */
    async function init() {
        // Check if we're returning from OAuth callback
        const hasCode = new URLSearchParams(window.location.search).has('code');

        if (hasCode) {
            // Handle callback
            await handleCallback();
        }

        // Set up event handlers
        initEventHandlers();
        fillDefaultPeriod();

        // Update UI
        updateAuthState();
    }

    // Start the application when DOM is ready
    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', init);
    } else {
        init();
    }
})();