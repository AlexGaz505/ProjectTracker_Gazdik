const crypto = require("node:crypto");
const { execFileSync } = require("node:child_process");
const password = crypto.randomBytes(12).toString("base64url");
const salt = crypto.randomBytes(16);
const hash = crypto.pbkdf2Sync(password, salt, 600000, 32, "sha256");
execFileSync("dotnet", [
  "user-secrets",
  "set",
  "Operator:Hash",
  Buffer.concat([salt, hash]).toString("base64"),
  "--project",
  "src/ProjectTracker.Api",
]);
console.log("admin@tracker.test  /  " + password);
