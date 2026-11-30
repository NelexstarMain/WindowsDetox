import { sanitizeDescription, sanitizeTitle } from './format.js';

export const LIMITS = {
  titleMax: 120,
  descriptionMax: 8000,
  logsMax: 32 * 1024,
  maxImages: 3,
  maxImageBytes: 2 * 1024 * 1024,
};

const VERSION_TEXT = /^[A-Za-z0-9 ._()+,/-]{1,64}$/;
const PREFIX_CHARACTERS = 16;
const SIGNATURES = [
  { extension: 'png', bytes: [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a] },
  { extension: 'jpg', bytes: [0xff, 0xd8, 0xff] },
];

const fail = (error) => ({ ok: false, error });

export function validateReport(input) {
  if (input === null || typeof input !== 'object' || Array.isArray(input)) {
    return fail('The report must be a JSON object.');
  }

  const { title, description, appVersion, osVersion, screenshots = [], logs } = input;
  if (typeof title !== 'string' || typeof description !== 'string') {
    return fail('Title and description must be text.');
  }

  const cleanTitle = sanitizeTitle(title);
  if (cleanTitle.length < 1 || cleanTitle.length > LIMITS.titleMax) {
    return fail(`The title must be 1 to ${LIMITS.titleMax} characters.`);
  }

  const cleanDescription = sanitizeDescription(description);
  if (cleanDescription.length < 1 || cleanDescription.length > LIMITS.descriptionMax) {
    return fail(`The description must be 1 to ${LIMITS.descriptionMax} characters.`);
  }

  const cleanLogs = checkLogs(logs);
  if (cleanLogs.error) {
    return fail(cleanLogs.error);
  }

  if (![appVersion, osVersion].every((text) => typeof text === 'string' && VERSION_TEXT.test(text))) {
    return fail('The version information is missing or malformed.');
  }

  if (!Array.isArray(screenshots) || screenshots.length > LIMITS.maxImages) {
    return fail(`At most ${LIMITS.maxImages} screenshots are accepted.`);
  }

  const images = [];
  for (const [index, screenshot] of screenshots.entries()) {
    const image = checkImage(screenshot);
    if (typeof image === 'string') {
      return fail(`Screenshot ${index + 1}: ${image}`);
    }
    images.push(image);
  }

  return { ok: true, value: { title: cleanTitle, description: cleanDescription, appVersion, osVersion, screenshots: images, ...(cleanLogs.text ? { logs: cleanLogs.text } : {}) } };
}

function checkLogs(logs) {
  if (logs === undefined) {
    return {};
  }

  if (typeof logs !== 'string') {
    return { error: 'The logs must be text.' };
  }

  const text = sanitizeDescription(logs);
  return text.length > LIMITS.logsMax ? { error: `The logs are longer than ${LIMITS.logsMax} characters.` } : { text };
}

function checkImage(base64) {
  if (typeof base64 !== 'string' || base64.length === 0 || base64.length % 4 !== 0) {
    return 'not valid base64.';
  }

  const padding = base64.endsWith('==') ? 2 : base64.endsWith('=') ? 1 : 0;
  if ((base64.length / 4) * 3 - padding > LIMITS.maxImageBytes) {
    return `larger than ${LIMITS.maxImageBytes / (1024 * 1024)} MB.`;
  }

  let head;
  try {
    head = decode(base64.slice(0, PREFIX_CHARACTERS));
    decode(base64.slice(-4));
  } catch {
    return 'not valid base64.';
  }

  const signature = SIGNATURES.find(({ bytes }) => bytes.length <= head.length && bytes.every((byte, i) => head[i] === byte));
  return signature ? { base64, extension: signature.extension } : 'not a PNG or JPEG image.';
}

function decode(base64) {
  return Uint8Array.from(atob(base64), (character) => character.charCodeAt(0));
}
