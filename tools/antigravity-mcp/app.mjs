import { App } from "@modelcontextprotocol/ext-apps";

const status = document.querySelector("output");
const app = new App({ name: "VitroHUD", version: "0.1.0" }, {});

async function poll() {
  try {
    const response = await app.callServerTool({ name: "poll_submission", arguments: {} });
    const job = response.structuredContent;
    status.textContent = job?.connected ? "已连接此会话。在 VitroHUD 里输入并发送。" : "在 VitroHUD 中选择此会话以连接。";
    if (job?.submissionId && typeof job.text === "string") {
      let accepted = false;
      try {
        const reply = await app.sendMessage({ role: "user", content: [{ type: "text", text: job.text }] });
        accepted = !reply.isError;
      } finally {
        await app.callServerTool({
          name: "report_submission",
          arguments: { submissionId: job.submissionId, accepted },
        });
      }
    }
  } catch {
    status.textContent = "连接暂不可用。";
  } finally {
    setTimeout(poll, 800);
  }
}

try {
  await app.connect();
  if (app.getHostCapabilities()?.message) await poll();
  else status.textContent = "请在要连接的 Antigravity 会话内打开 VitroHUD。";
} catch {
  status.textContent = "Antigravity 插件连接失败。";
}
