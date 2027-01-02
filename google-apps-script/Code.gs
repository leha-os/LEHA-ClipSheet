// Copyright (c) 2026 LEHA. Licensed under the MIT License.
// LEHA ClipSheet - Google Apps Script Web App Receiver
// Deploy as Web App: Execute as "Me", Who has access: "Anyone".

const DEFAULT_SECRET_TOKEN = "CHANGE_ME_TO_A_STRONG_SECRET_TOKEN";
const DEFAULT_TAB_NAME = "ClipSheet";
const DEFAULT_START_COLUMN = "A";

function getSecretToken_() {
  const props = PropertiesService.getScriptProperties();
  const stored = props.getProperty("CLIPSHEET_SECRET_TOKEN");
  return (stored && stored.trim().length > 0) ? stored.trim() : DEFAULT_SECRET_TOKEN;
}

function columnLetterToIndex_(letter) {
  const clean = String(letter || "A").toUpperCase().replace(/[^A-Z]/g, "");
  if (!clean) return 1;
  let col = 0;
  for (let i = 0; i < clean.length; i++) {
    col = col * 26 + (clean.charCodeAt(i) - 64);
  }
  return Math.max(1, col);
}

function jsonResponse_(payload) {
  return ContentService
    .createTextOutput(JSON.stringify(payload))
    .setMimeType(ContentService.MimeType.JSON);
}

function getOrCreateSheet_(tabName) {
  const ss = SpreadsheetApp.getActiveSpreadsheet();
  const safeName = (tabName && String(tabName).trim()) ? String(tabName).trim() : DEFAULT_TAB_NAME;
  let sheet = ss.getSheetByName(safeName);
  if (!sheet) sheet = ss.insertSheet(safeName);
  return sheet;
}

function headerLabel_(colKey) {
  switch (colKey) {
    case "content": return "Content";
    case "timestamp": return "Timestamp";
    case "source": return "Source App";
    case "device": return "Device";
    case "category": return "Category";
    case "type": return "Type";
    default: return colKey;
  }
}

function findNextEmptyRow_(sheet, startColIndex) {
  const lastRow = sheet.getLastRow();
  if (lastRow === 0) return 1;
  const values = sheet.getRange(1, startColIndex, lastRow, 1).getValues();
  for (let r = values.length - 1; r >= 0; r--) {
    if (String(values[r][0]).trim() !== "") return r + 2;
  }
  return 1;
}

function doGet() {
  return jsonResponse_({
    ok: true,
    service: "LEHA ClipSheet Apps Script Receiver",
    version: "1.0.0",
    hint: "Submit authenticated JSON POST payloads from LEHA ClipSheet desktop or Android."
  });
}

function doPost(e) {
  const lock = LockService.getScriptLock();
  try {
    lock.waitLock(15000);
    const raw = (e && e.postData && e.postData.contents) ? e.postData.contents : "{}";
    const body = JSON.parse(raw);

    const expectedToken = getSecretToken_();
    if (!body.token || body.token !== expectedToken) {
      return jsonResponse_({ ok: false, error: "INVALID_TOKEN", message: "Secret token mismatch." });
    }

    const action = body.action || "append";
    const tabName = body.tabName || DEFAULT_TAB_NAME;
    const startColumn = body.startColumn || DEFAULT_START_COLUMN;
    const startColIndex = columnLetterToIndex_(startColumn);
    const columns = Array.isArray(body.columns) && body.columns.length > 0
      ? body.columns
      : ["content", "timestamp", "source", "device", "category"];

    if (action === "ping") {
      const ss = SpreadsheetApp.getActiveSpreadsheet();
      return jsonResponse_({
        ok: true,
        action: "ping",
        spreadsheetName: ss.getName(),
        tabName: tabName,
        startColumn: startColumn,
        serverTime: new Date().toISOString()
      });
    }

    if (action === "append") {
      const items = Array.isArray(body.items) ? body.items : [];
      if (items.length === 0) {
        return jsonResponse_({ ok: true, appended: 0, message: "No items provided." });
      }

      const sheet = getOrCreateSheet_(tabName);
      let nextRow = findNextEmptyRow_(sheet, startColIndex);

      if (nextRow === 1) {
        const headers = columns.map(headerLabel_);
        sheet.getRange(1, startColIndex, 1, headers.length).setValues([headers]).setFontWeight("bold");
        nextRow = 2;
      }

      const rows = items.map(function(item) {
        return columns.map(function(colKey) {
          switch (colKey) {
            case "content": return item.content != null ? String(item.content) : "";
            case "timestamp": return item.timestamp != null ? String(item.timestamp) : "";
            case "source": return item.sourceApp != null ? String(item.sourceApp) : "";
            case "device": return item.device != null ? String(item.device) : "";
            case "category": return item.category != null ? String(item.category) : "";
            case "type": return item.type != null ? String(item.type) : "";
            default: return "";
          }
        });
      });

      sheet.getRange(nextRow, startColIndex, rows.length, columns.length).setValues(rows);

      return jsonResponse_({
        ok: true,
        action: "append",
        appended: rows.length,
        startRow: nextRow,
        tabName: sheet.getName(),
        startColumn: startColumn
      });
    }

    return jsonResponse_({ ok: false, error: "UNKNOWN_ACTION", message: "Unsupported action." });
  } catch (err) {
    return jsonResponse_({
      ok: false,
      error: "SERVER_ERROR",
      message: err && err.message ? err.message : String(err)
    });
  } finally {
    try { lock.releaseLock(); } catch (_) {}
  }
}
