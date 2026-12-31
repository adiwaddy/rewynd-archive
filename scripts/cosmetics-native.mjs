import { createHash } from 'node:crypto';

/** Stable public ID. Native IDs stay in the separate launcher-only manifest. */
export function stableOutfitId(value) {
  return `rw-${createHash('sha1').update(String(value)).digest('hex').slice(0, 16)}`;
}

export function templateIdOf(value) {
  const raw = String(value || '');
  return raw.includes(':') ? raw : `AthenaCharacter:${raw}`;
}

/**
 * Convert the source variant metadata into the exact MCP/admin style contract.
 * The public style array uses the same flattened order, so its index addresses
 * this array without exposing internal template or channel names in the UI.
 */
export function nativeCatalogItem(item) {
  const variants = Array.isArray(item?.variants) ? item.variants : [];
  const defaults = variants.flatMap((variant) => {
    const channel = String(variant?.channel || '').trim();
    const options = Array.isArray(variant?.options) ? variant.options : [];
    // The source sometimes omits `default`; its first option is the base style.
    const active = String(variant?.default || options[0]?.tag || '').trim();
    return channel && active ? [{ channel, tags: [active], active }] : [];
  });
  const styles = variants.flatMap((variant) => {
    const channel = String(variant?.channel || '').trim();
    return (Array.isArray(variant?.options) ? variant.options : [])
      // Match the public catalog exactly: entries without a public name/render
      // are not selectable and therefore must not shift a style's native index.
      .filter((option) => option?.name && option?.image)
      .flatMap((option) => {
        const tag = String(option?.tag || option?.name || '').trim();
        return channel && tag ? [{ channel, tags: [tag], active: tag }] : [];
      });
  });
  return {
    templateId: templateIdOf(item?.id),
    styles,
    defaults,
  };
}

export function nativeManifest(entries, generatedAt = new Date().toISOString()) {
  return {
    version: 1,
    generatedAt,
    total: Object.keys(entries).length,
    items: entries,
  };
}
