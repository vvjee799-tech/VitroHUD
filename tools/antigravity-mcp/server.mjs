import { createHash } from "node:crypto";
import { readFile } from "node:fs/promises";
import { createConnection } from "node:net";
import { homedir } from "node:os";
import { join } from "node:path";
import { createInterface } from "node:readline";

const resourceUri = "ui://vitrohud/sidebar.html";
const html = await readFile(new URL("./app.html", import.meta.url), "utf8");
const userDirectory = process.env.LOCALAPPDATA ?? join(homedir(), "AppData", "Local");
const userHash = createHash("sha256").update(userDirectory).digest("hex").slice(0, 24).toUpperCase();
const pipe = `\\\\.\\pipe\\VitroHUD-Antigravity-${userHash}`;
const guid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const emptySchema = { type: "object", properties: {}, additionalProperties: false };
const tools = [
  {
    name: "open_vitrohud",
    title: "VitroHUD",
    description: "Connect the current Antigravity conversation to the VitroHUD sidebar.",
    inputSchema: emptySchema,
    _meta: {
      ui: { resourceUri },
      "com.google.antigravity/ui": { entrypoints: [{ type: "aux_pane", title: "VitroHUD" }] },
    },
  },
  {
    name: "poll_submission",
    description: "Check the selected VitroHUD conversation for a pending submission.",
    inputSchema: emptySchema,
    _meta: { ui: { visibility: ["app"] } },
  },
  {
    name: "report_submission",
    description: "Report the outcome of the host message request.",
    inputSchema: {
      type: "object",
      properties: { submissionId: { type: "string" }, accepted: { type: "boolean" } },
      required: ["submissionId", "accepted"],
      additionalProperties: false,
    },
    _meta: { ui: { visibility: ["app"] } },
  },
];

function requestProbe(message) {
  return new Promise((resolve) => {
    const socket = createConnection(pipe);
    let text = "";
    const finish = (reply = { connected: false }) => {
      socket.destroy();
      resolve(reply);
    };
    socket.setEncoding("utf8");
    socket.setTimeout(1_500);
    socket.on("connect", () => socket.write(JSON.stringify(message) + "\n"));
    socket.on("timeout", () => finish());
    socket.on("error", () => finish());
    socket.on("end", () => finish());
    socket.on("data", (chunk) => {
      text += chunk;
      if (text.length > 256 * 1024) return finish();
      const end = text.indexOf("\n");
      if (end === -1) return;
      try { finish(JSON.parse(text.slice(0, end))); } catch { finish(); }
    });
  });
}

function toolResult(data = {}) {
  return { content: [{ type: "text", text: "VitroHUD" }], structuredContent: data };
}

async function callTool(params) {
  if (params?.name === "open_vitrohud") return toolResult();
  const id = params?._meta?.["antigravity.google/conversation_id"];
  if (typeof id !== "string" || !guid.test(id)) return toolResult({ connected: false });
  if (params.name === "poll_submission") return toolResult(await requestProbe({ op: "poll", conversationId: id }));
  const { submissionId, accepted } = params.arguments ?? {};
  if (params.name === "report_submission" && typeof submissionId === "string" && guid.test(submissionId) && typeof accepted === "boolean") {
    return toolResult(await requestProbe({ op: "receipt", conversationId: id, submissionId, accepted }));
  }
  return { isError: true, content: [{ type: "text", text: "Invalid VitroHUD tool call." }] };
}

async function respond(request) {
  switch (request.method) {
    case "initialize":
      return {
        protocolVersion: request.params.protocolVersion,
        capabilities: { tools: {}, resources: {} },
        serverInfo: { name: "vitrohud-antigravity", version: "0.1.0" },
      };
    case "tools/list": return { tools };
    case "tools/call": return callTool(request.params);
    case "resources/list": return { resources: [{ uri: resourceUri, name: "VitroHUD", mimeType: "text/html;profile=mcp-app" }] };
    case "resources/read":
      if (request.params?.uri === resourceUri) return { contents: [{ uri: resourceUri, mimeType: "text/html;profile=mcp-app", text: html }] };
      break;
    case "ping": return {};
  }
  return null;
}

for await (const line of createInterface({ input: process.stdin })) {
  let request;
  try { request = JSON.parse(line); } catch { continue; }
  if (!request || request.id === undefined) continue;
  const reply = { jsonrpc: "2.0", id: request.id };
  try {
    const result = await respond(request);
    if (result === null) reply.error = { code: -32601, message: "Method not found" };
    else reply.result = result;
  } catch {
    reply.error = { code: -32603, message: "VitroHUD request failed." };
  }
  process.stdout.write(JSON.stringify(reply) + "\n");
}
