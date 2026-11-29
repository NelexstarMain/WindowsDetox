const FORBIDDEN_CHARACTERS = /[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F​-‏‪-‮⁦-⁩﻿]/g;
const WRAP_WIDTH = 100;

export function sanitizeTitle(text) {
  return text.replace(FORBIDDEN_CHARACTERS, '').replace(/\s+/g, ' ').trim();
}

export function sanitizeDescription(text) {
  return text.replace(/\r\n?/g, '\n').replace(FORBIDDEN_CHARACTERS, '').trim();
}

export function wrapLines(text, width = WRAP_WIDTH) {
  return text.split('\n').flatMap((line) => wrapLine(line, width)).join('\n');
}

function wrapLine(line, width) {
  if (line.length <= width) {
    return [line];
  }

  const lines = [];
  let current = '';
  for (const word of line.split(' ')) {
    let rest = Array.from(word);
    while (rest.length > width) {
      if (current) {
        lines.push(current);
        current = '';
      }
      lines.push(rest.slice(0, width).join(''));
      rest = rest.slice(width);
    }

    const piece = rest.join('');
    if (!current) {
      current = piece;
    } else if (current.length + 1 + piece.length <= width) {
      current += ` ${piece}`;
    } else {
      lines.push(current);
      current = piece;
    }
  }

  if (current) {
    lines.push(current);
  }
  return lines;
}

function fenceFor(text) {
  const longestRun = Math.max(0, ...(text.match(/`+/g) ?? []).map((run) => run.length));
  return '`'.repeat(Math.max(3, longestRun + 1));
}

export function buildIssueBody({ description, appVersion, osVersion, imageUrls }) {
  const text = wrapLines(description);
  const fence = fenceFor(text);
  const lines = [
    `**App version:** \`${appVersion}\``,
    `**Windows:** \`${osVersion}\``,
    '',
    '### Description',
    '',
    `${fence}text`,
    text,
    fence,
  ];

  if (imageUrls.length > 0) {
    lines.push('', '### Screenshots', '');
    imageUrls.forEach((url, index) => lines.push(`![Screenshot ${index + 1}](${url})`, ''));
  } else {
    lines.push('');
  }

  lines.push('---', '_Sent from the "Report a problem" form of the app._');
  return lines.join('\n');
}
