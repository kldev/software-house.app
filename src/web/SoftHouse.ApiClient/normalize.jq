# What .NET writes and Kiota reads differently, so the client gets plain types instead of wrappers:
#  - a number is "number or string" (JSON from a browser may quote it): only the number stays;
#  - money and hours are "double" in the document, decimal in the code;
#  - "null or a schema" is the schema itself: every property of a Kiota model is nullable anyway.
walk(
  if type == "object" then
    (if (.type | type) == "array" and (.type | index("string")) and ((.type | index("number")) or (.type | index("integer")))
     then .type -= ["string"] | del(.pattern) else . end)
    | (if .format == "double" then .format = "decimal" else . end)
    | (if (.oneOf | type) == "array" and (.oneOf | length) == 2 and any(.oneOf[]; . == {"type": "null"})
       then (.oneOf | map(select(. != {"type": "null"})) | .[0]) else . end)
    | (if (.enum | type) == "array" then .enum -= [null] else . end)
  else . end
)
| del(.servers)
