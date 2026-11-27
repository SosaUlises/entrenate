const messages = {
  localLimit: "Alcanzaste un límite temporal de Coach. Esperá un momento.",
  providerBusy: "Coach está ocupado. Intentá más tarde.",
  providerTimeout: "Coach no respondió a tiempo.",
  providerUnavailable: "El servicio de Coach no está disponible en este momento.",
};

export function getCoachProviderMessage(status?: number, problemCode?: string): string | undefined {
  if (status === 429) return messages.localLimit;
  if (status === 504) return messages.providerTimeout;
  if (status === 503 && problemCode === "ProviderRateLimited") return messages.providerBusy;
  if (status === 502 || status === 503) return messages.providerUnavailable;
  return undefined;
}

export function isCoachProviderMessage(message: string): boolean {
  return Object.values(messages).includes(message);
}
