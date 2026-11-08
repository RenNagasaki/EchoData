#!/usr/bin/env node
// .claude/verify.js — das EINE Prüfkommando dieses Projekts.
//
// Aufruf:  node .claude/verify.js      (keine Argumente, aus dem Repo-Wurzelverzeichnis)
//
// Vertrag (global, siehe CLAUDE.md, 'Verify-Konvention'):
//   exit 0    = Build UND Tests grün
//   exit != 0 = kaputt; stdout/stderr enthalten den ersten echten Fehler
//
// Was geprüft wird: EchoScd.sln bauen (Bibliothek netstandard2.0, Warnungen = Fehler),
// danach EchoScd.Tests (xUnit, net10.0) ohne erneuten Build, und ein Quelltext-Grep:
// kein Code für OGG-Einträge oder Entschlüsselung (Plan echokraut/docs/plans/game-voice-reference.md §2.3/§5.4).

const { spawnSync } = require("child_process");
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
const libDir = path.join(root, "EchoScd");
for (const f of fs.readdirSync(libDir, { recursive: true })) {
  if (!f.endsWith(".cs") || f.split(path.sep).includes("obj") || f.split(path.sep).includes("bin")) continue;
  const lines = fs.readFileSync(path.join(libDir, f), "utf8").split("\n");
  lines.forEach((line, i) => {
    if (forbidden.test(line)) {
      console.error(`verify: verbotener OGG-/Entschluesselungs-Code in EchoScd/${f}:${i + 1}: ${line.trim()}`);
      process.exit(4);
    }
  });
}

step("dotnet", ["build", "EchoScd.sln", "-c", "Debug", "--nologo", "-v", "q"]);
step("dotnet", ["test", "EchoScd.sln", "-c", "Debug", "--no-build", "--nologo"]);
console.log("verify: gruen");
