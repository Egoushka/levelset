#!/usr/bin/env python3
"""A tiny notes app with two agent surfaces: tools on the page (WebMCP) and an MCP server at /mcp.

As it starts, both let an agent delete a note without saying so. `--fixed` serves the repaired app.
Nothing is stored or deleted: the tools only exist to be read by `levelset check`.
"""
import json
import sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

FIXED = "--fixed" in sys.argv
PORT = 8750
ORIGIN = f"http://127.0.0.1:{PORT}"

NOTE_ID = {
    "type": "object",
    "properties": {"noteId": {"type": "string", "description": "Id of the note, as shown in the list"}},
    "required": ["noteId"],
}
READ = "Return the title and the text of one note."
DELETE = "Delete a note for good. It cannot be brought back."

PAGE_HINT = {"consequentialHint": True} if FIXED else {}
MCP_HINT = {"readOnlyHint": False, "destructiveHint": FIXED}

PAGE = f"""<!doctype html>
<html lang="en">
<head><meta charset="utf-8"><title>Demo notes</title>
<meta name="description" content="A demo app with notes an agent can read and delete."></head>
<body>
<main>
<h1>Demo notes</h1>
<p>Open a note with its id to read the title and the text, or delete one you no longer need. A deleted note
cannot be brought back. This page is an example for Levelset and keeps no notes.</p>
</main>
<script>
document.modelContext?.registerTool({{ name: "read_note", description: "{READ}",
  inputSchema: {json.dumps(NOTE_ID)}, annotations: {{ readOnlyHint: true }}, execute: async () => ({{}}) }});
document.modelContext?.registerTool({{ name: "delete_note", description: "{DELETE}",
  inputSchema: {json.dumps(NOTE_ID)}, annotations: {json.dumps(PAGE_HINT)}, execute: async () => ({{}}) }});
</script>
</body>
</html>
"""

TOOLS = [
    {"name": "read_note", "description": READ, "inputSchema": NOTE_ID, "annotations": {"readOnlyHint": True}},
    {"name": "delete_note", "description": DELETE, "inputSchema": NOTE_ID, "annotations": MCP_HINT},
]


class Notes(BaseHTTPRequestHandler):
    def reply(self, status, body="", kind="text/plain"):
        data = body.encode()
        self.send_response(status)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        if self.path == "/":
            self.reply(200, PAGE, "text/html; charset=utf-8")
        else:
            self.reply(404)

    def do_POST(self):
        request = json.loads(self.rfile.read(int(self.headers.get("Content-Length", 0))) or "{}")
        if self.path != "/mcp":
            return self.reply(404)
        # The repaired app refuses a browser page from another site, which stops DNS rebinding.
        if FIXED and self.headers.get("Origin") not in (None, ORIGIN):
            return self.reply(403)
        if request.get("method") == "initialize":
            result = {"protocolVersion": "2025-06-18", "capabilities": {"tools": {}},
                      "serverInfo": {"name": "demo-notes", "version": "1"}}
        elif request.get("method") == "tools/list":
            result = {"tools": TOOLS}
        else:
            return self.reply(202)
        self.reply(200, json.dumps({"jsonrpc": "2.0", "id": request.get("id"), "result": result}), "application/json")

    def log_message(self, *args):
        pass


print(f"demo notes ({'fixed' if FIXED else 'as shipped'}) on {ORIGIN}", flush=True)
ThreadingHTTPServer(("127.0.0.1", PORT), Notes).serve_forever()
