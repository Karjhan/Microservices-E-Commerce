import { Fragment } from 'react';

type Part = { kind: 'text' | 'code'; text: string };

export function splitMessageContent(content: string): Part[] {
  const parts: Part[] = [];
  const fence = /```[^\n`]*\n?([\s\S]*?)(?:```|$)/g;
  let last = 0;

  for (const match of content.matchAll(fence)) {
    const start = match.index ?? 0;
    if (start > last) parts.push({ kind: 'text', text: content.slice(last, start) });
    parts.push({ kind: 'code', text: match[1].replace(/\n$/, '') });
    last = start + match[0].length;
  }

  if (last < content.length) parts.push({ kind: 'text', text: content.slice(last) });
  return parts;
}

export function MessageContent({ content }: { content: string }) {
  return (
    <>
      {splitMessageContent(content)
        .filter((part) => part.kind === 'code' || part.text.trim() !== '')
        .map((part, index) => (
        <Fragment key={index}>
          {part.kind === 'code' ? (
            <pre className="my-1 max-w-full overflow-x-auto rounded bg-background/60 p-2 text-xs">
              <code>{part.text}</code>
            </pre>
          ) : (
            <p className="whitespace-pre-wrap break-words text-sm [overflow-wrap:anywhere]">{part.text}</p>
          )}
        </Fragment>
      ))}
    </>
  );
}
