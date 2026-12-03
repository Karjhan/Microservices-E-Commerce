'use client';

import { useEffect, useState, type CSSProperties } from 'react';
import Link from 'next/link';
import { Send, X, MessageCircle } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Badge } from '@/components/ui/badge';
import { MessageContent } from '@/components/chat/message-content';
import { useChat } from '@/hooks/queries/use-chat';
import { useStickToBottom } from '@/hooks/use-stick-to-bottom';
import { useVisualViewport } from '@/hooks/use-visual-viewport';
import type { ChatResponse } from '@/types/search';

interface Message {
  role: 'user' | 'assistant';
  content: string;
  sources?: ChatResponse['sources'];
}

export function ChatWidget() {
  const [isOpen, setIsOpen] = useState(false);
  const [messages, setMessages] = useState<Message[]>([]);
  const [input, setInput] = useState('');
  const chatMutation = useChat();
  const { ref: listRef, onScroll, scrollToBottom, followIfStuck } = useStickToBottom<HTMLDivElement>();
  const viewport = useVisualViewport(isOpen);

  useEffect(() => {
    if (isOpen) followIfStuck();
  }, [messages, chatMutation.isPending, isOpen, followIfStuck]);

  useEffect(() => {
    if (isOpen) scrollToBottom();
  }, [isOpen, scrollToBottom]);

  const handleSend = async () => {
    if (!input.trim() || chatMutation.isPending) return;
    const userMessage: Message = { role: 'user', content: input.trim() };
    setMessages((prev) => [...prev, userMessage]);
    setInput('');
    scrollToBottom();

    try {
      const response = await chatMutation.mutateAsync({ query: userMessage.content });
      setMessages((prev) => [
        ...prev,
        { role: 'assistant', content: response.answer, sources: response.sources },
      ]);
    } catch {
      setMessages((prev) => [
        ...prev,
        { role: 'assistant', content: 'Sorry, I could not process your request. Please try again.' },
      ]);
    }
  };

  if (!isOpen) {
    return (
      <Button
        onClick={() => setIsOpen(true)}
        size="icon"
        className="fixed bottom-4 right-4 z-50 h-14 w-14 rounded-full shadow-lg sm:bottom-6 sm:right-6"
        aria-label="Open chat"
      >
        <MessageCircle className="h-6 w-6" />
      </Button>
    );
  }

  const panelStyle = viewport
    ? ({
        '--chat-vh': `${viewport.height}px`,
        '--chat-inset': `${viewport.bottomInset}px`,
      } as CSSProperties)
    : undefined;

  return (
    <div
      data-testid="chat-panel"
      role="dialog"
      aria-label="Shopping assistant"
      style={panelStyle}
      className="fixed inset-x-4 bottom-[calc(1rem+var(--chat-inset,0px))] z-50 flex h-[min(500px,calc(var(--chat-vh,100dvh)-5rem))] flex-col overflow-hidden rounded-lg border bg-background shadow-xl sm:inset-x-auto sm:right-6 sm:bottom-[calc(1.5rem+var(--chat-inset,0px))] sm:w-96 sm:max-w-[calc(100vw-3rem)]"
    >
      <div className="flex shrink-0 items-center justify-between border-b px-4 py-3">
        <h3 className="font-semibold">Shopping Assistant</h3>
        <Button variant="ghost" size="icon" onClick={() => setIsOpen(false)} aria-label="Close chat">
          <X className="h-4 w-4" />
        </Button>
      </div>

      <div
        ref={listRef}
        onScroll={onScroll}
        data-testid="chat-messages"
        role="log"
        aria-live="polite"
        className="min-h-0 flex-1 overflow-y-auto overscroll-contain p-4"
      >
        <div className="min-w-0 space-y-4">
          {messages.length === 0 && (
            <p className="text-sm text-muted-foreground text-center py-8">
              Ask me about 3D-printed products, materials, or compatibility!
            </p>
          )}
          {messages.map((msg, i) => (
            <div
              key={i}
              data-testid={`chat-message-${msg.role}`}
              className={`flex min-w-0 ${msg.role === 'user' ? 'justify-end' : 'justify-start'}`}
            >
              <div
                className={`min-w-0 max-w-[85%] break-words rounded-lg px-3 py-2 [overflow-wrap:anywhere] ${msg.role === 'user' ? 'bg-primary text-primary-foreground' : 'bg-muted'}`}
              >
                <MessageContent content={msg.content} />
                {msg.sources && msg.sources.length > 0 && (
                  <div className="mt-2 flex min-w-0 flex-wrap gap-1">
                    {msg.sources.slice(0, 3).map((source) => (
                      <Link key={source.product_id} href={`/products/${source.product_id}`} className="min-w-0 max-w-full">
                        <Badge variant="outline" className="max-w-full cursor-pointer text-xs hover:bg-accent">
                          <span className="truncate">{source.name}</span>
                        </Badge>
                      </Link>
                    ))}
                  </div>
                )}
              </div>
            </div>
          ))}
          {chatMutation.isPending && (
            <div className="flex justify-start">
              <div className="rounded-lg bg-muted px-3 py-2">
                <p className="text-sm text-muted-foreground">Thinking...</p>
              </div>
            </div>
          )}
        </div>
      </div>

      <div className="shrink-0 border-t p-4">
        <div className="flex gap-2">
          <Input
            value={input}
            onChange={(e) => setInput(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && !e.shiftKey && handleSend()}
            placeholder="Ask about products..."
            aria-label="Message"
            disabled={chatMutation.isPending}
          />
          <Button size="icon" className="shrink-0" onClick={handleSend} disabled={chatMutation.isPending || !input.trim()} aria-label="Send message">
            <Send className="h-4 w-4" />
          </Button>
        </div>
      </div>
    </div>
  );
}
