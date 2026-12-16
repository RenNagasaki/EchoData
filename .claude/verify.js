#!/usr/bin/env node
// .claude/verify.js — das EINE Prüfkommando dieses Projekts.
//
// Aufruf:  node .claude/verify.js      (keine Argumente, aus dem Repo-Wurzelverzeichnis)
//
// Vertrag (global, siehe CLAUDE.md, 'Verify-Konvention'):
//   exit 0    = Build UND Tests grün
//   exit != 0 = kaputt; stdout/stderr enthalten den ersten echten Fehler
//
// What is checked: build EchoData.sln (library net10.0, warnings = errors), then EchoData.Tests
// (xUnit) without a rebuild, and a source grep over the whole library: no code for Ogg-coded entries
// or decryption (plan echokraut/docs/plans/game-voice-reference.md 2.3/5.4).
// Parallelism: 80 % of the cores, split across VERIFY_AGENTS parallel verify runs (default 1).

const { spawnSync } = require("child_process");
const os = require("os");
const fs = require("fs");
const path = require("path");

const root = path.resolve(__dirname, "..");

function step(cmd, args) {
  const r = spawnSync(cmd, args, { stdio: "inherit", cwd: root });
  if (r.error) {
    console.error(`verify: '${cmd}' nicht ausfuehrbar — ${r.error.message}`);
    process.exit(127);
  }
  if (r.status !== 0) process.exit(r.status === null ? 1 : r.status);
}

// Schutzgelaender im Quelltext der Bibliothek (Tests duerfen die Woerter nennen).
const forbidden = /ScdOggEntry|OggCrypt|CryptType|\bXor[A-Z(]|\^=\s*0x|Vorbis/;
const libDir = path.join(root, "EchoData");
for (const f of fs.readdirSync(libDir, { recursive: true })) {
  if (!f.endsWith(".cs") || f.split(path.sep).includes("obj") || f.split(path.sep).includes("bin")) continue;
  const lines = fs.readFileSync(path.join(libDir, f), "utf8").split("\n");
  lines.forEach((line, i) => {
    if (forbidden.test(line)) {
      console.error(`verify: verbotener OGG-/Entschluesselungs-Code in EchoData/${f}:${i + 1}: ${line.trim()}`);
      process.exit(4);
    }
  });
}

const agents = Math.max(1, Number(process.env.VERIFY_AGENTS) || 1);
const workers = Math.max(1, Math.floor((os.cpus().length * 0.8) / agents));

step("dotnet", ["build", "EchoData.sln", "-c", "Debug", "--nologo", "-v", "q", `-m:${workers}`]);
step("dotnet", ["test", "EchoData.sln", "-c", "Debug", "--no-build", "--nologo", "--", `xUnit.MaxParallelThreads=${workers}`]);
console.log("verify: gruen");
