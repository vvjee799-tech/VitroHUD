import { readdir, readFile, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { build } from "esbuild";

const result = await build({
  entryPoints: ["app.mjs"],
  bundle: true,
  minify: true,
  format: "esm",
  write: false,
  legalComments: "inline",
  metafile: true,
});
const script = result.outputFiles[0].text.replace(/<\/script/gi, "<\\/script");
await writeFile("app.html", `<!doctype html>
<html lang="zh-CN">
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>VitroHUD</title>
<style>body{color-scheme:light dark;background:Canvas;color:CanvasText;font:14px system-ui;padding:12px}</style>
<output aria-live="polite">正在连接 VitroHUD…</output>
<script type="module">${script}</script>
</html>`);

const packages = new Set();
for (const output of Object.values(result.metafile.outputs)) {
  for (const [file, details] of Object.entries(output.inputs)) {
    if (details.bytesInOutput === 0) continue;
    const packageName = /(?:^|\/)node_modules\/((?:@[^/]+\/)?[^/]+)\//.exec(file.replaceAll("\\", "/"))?.[1];
    if (packageName) packages.add(packageName);
  }
}
const notices = [];
for (const packageName of [...packages].sort()) {
  const directory = join("node_modules", packageName);
  const files = (await readdir(directory)).filter((file) => /^(?:licen[cs]e|notice)(?:\..+)?$/i.test(file));
  if (files.length === 0) throw new Error(`Missing license file for ${packageName}`);
  for (const file of files.sort()) {
    notices.push(`${packageName} — ${file}\n\n${await readFile(join(directory, file), "utf8")}`);
  }
}
await writeFile("THIRD_PARTY_LICENSES.txt", notices.join("\n\n"));
