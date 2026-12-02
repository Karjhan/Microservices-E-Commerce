'use client';

import { useMutation } from '@tanstack/react-query';
import { trackAssistantQuestion } from '@/lib/analytics/tracker';
import { chat } from '@/lib/api/search';
import type { ChatRequest, ChatResponse } from '@/types/search';

export function useChat() {
  return useMutation({
    mutationFn: async (request: ChatRequest) => {
      const response = await chat(request);
      trackAssistantQuestion(request.query, response.sources?.length ?? 0);
      return response;
    },
  });
}
