// The build lowers syntax but does not add missing methods. Svelte's runtime calls
// replaceAll (Safari 13.1) on template strings, always with a plain string pattern.
const proto = String.prototype as unknown as Record<string, unknown>;

if (!proto.replaceAll) {
  Object.defineProperty(proto, 'replaceAll', {
    configurable: true,
    writable: true,
    value(this: string, pattern: string, replacement: string) {
      return this.split(pattern).join(replacement);
    }
  });
}

export {};
