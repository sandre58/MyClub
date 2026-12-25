// SubagentStart does not add plain stdout to the context, so the rule is wrapped in the JSON form.
import { readFileSync } from 'node:fs'

process.stdout.write(
  JSON.stringify({
    hookSpecificOutput: {
      hookEventName: 'SubagentStart',
      additionalContext: readFileSync(process.argv[2], 'utf8'),
    },
  }),
)
