# Google Sheets Direct Sync Deployment Guide

Connect both **LEHA ClipSheet for Windows** and **LEHA ClipSheet for Android** to the same Google Sheet with zero third-party middleware. Data streams directly over HTTPS from your devices into your own spreadsheet.

---

## Step 1: Create or Open Your Target Google Sheet

1. Open Google Sheets and create a new spreadsheet (for example, **LEHA ClipSheet Ledger**).
2. In the top menu bar, navigate to **Extensions** -> **Apps Script**.

## Step 2: Install `Code.gs`

1. Delete any default template code inside the Apps Script editor.
2. Copy the complete contents of `google-apps-script/Code.gs` and paste it into the editor.
3. Replace `DEFAULT_SECRET_TOKEN` with a strong random secret string (or configure `CLIPSHEET_SECRET_TOKEN` under **Project Settings** -> **Script Properties**).
4. Press **Ctrl + S** to save the script project.

## Step 3: Deploy as a Web App

1. Click **Deploy** -> **New deployment**.
2. Click the gear icon beside **Select type** and choose **Web app**.
3. Configure the deployment fields:
   - **Description:** `LEHA ClipSheet Sync v1.0.0`
   - **Execute as:** **Me**
   - **Who has access:** **Anyone** *(Every POST request is authenticated by your Secret Token inside `doPost`, preventing unauthorized writes).*
4. Click **Deploy**.
5. When prompted for permissions on first deployment, click **Authorize access**, select your Google account, choose **Advanced** -> **Go to project (unsafe)**, and click **Allow**.
6. Copy the generated **Web App URL** ending in `/exec`.

## Step 4: Configure Windows and Pair Android via QR Code

1. Launch **LEHA ClipSheet** on Windows and open **Settings** -> **Google Sheets Sync**.
2. Paste your **Web App URL** and enter your **Secret Token**.
3. Set your **Tab Name** (default `ClipSheet`), **Start Column** (default `A`), and select desired columns (`Content`, `Timestamp`, `Source App`, `Device`, `Category`).
4. Click **Test Connection**. A confirmation banner will display your connected spreadsheet title.
5. Click **Show Config QR** to display your transfer QR code.
6. Launch **LEHA ClipSheet** on Android -> **Settings** -> **Scan Config QR** and point the camera at your PC screen. Both devices now sync into the exact same sheet.

## Troubleshooting

- **`INVALID_TOKEN`**: Verify that the Secret Token in `Code.gs` (or Script Properties) matches the token in Settings with no trailing spaces.
- **HTTP 401 or HTML Login Page**: Ensure **Who has access** is set to **Anyone**. After editing `Code.gs`, always deploy via **Deploy** -> **Manage deployments** -> **Edit** -> **New version**.
- **Offline Capture**: Items captured offline remain queued in local `clipsheet.db` with `Pending` status and automatically flush when connectivity returns or when you trigger **Retry Failed**.
