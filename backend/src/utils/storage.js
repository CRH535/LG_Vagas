import { randomUUID } from 'node:crypto';
import path from 'node:path';
import { getSupabaseAdmin } from '../config/supabase.js';
import { getEnv } from '../config/env.js';
import { ApiError } from './api-error.js';

const allowedExtensions = new Map([
  ['image/jpeg', '.jpg'], ['image/png', '.png'], ['image/webp', '.webp'],
  ['application/pdf', '.pdf'], ['application/msword', '.doc'],
  ['application/vnd.openxmlformats-officedocument.wordprocessingml.document', '.docx']
]);

const startsWith = (buffer, bytes) => buffer.subarray(0, bytes.length).equals(Buffer.from(bytes));

function hasValidSignature(file) {
  const { buffer, mimetype } = file;
  if (!Buffer.isBuffer(buffer)) {return false;}
  if (mimetype === 'image/jpeg') {return startsWith(buffer, [0xff, 0xd8, 0xff]);}
  if (mimetype === 'image/png') {return startsWith(buffer, [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]);}
  if (mimetype === 'image/webp') {return buffer.subarray(0, 4).toString() === 'RIFF' && buffer.subarray(8, 12).toString() === 'WEBP';}
  if (mimetype === 'application/pdf') {return buffer.subarray(0, 5).toString() === '%PDF-';}
  if (mimetype === 'application/msword') {return startsWith(buffer, [0xd0, 0xcf, 0x11, 0xe0, 0xa1, 0xb1, 0x1a, 0xe1]);}
  if (mimetype === 'application/vnd.openxmlformats-officedocument.wordprocessingml.document') {
    return startsWith(buffer, [0x50, 0x4b, 0x03, 0x04])
      && buffer.includes(Buffer.from('[Content_Types].xml'))
      && buffer.includes(Buffer.from('word/'));
  }
  return false;
}

export async function uploadFile({ bucket, ownerId, file, publicFile = true }) {
  if (!file) {
    throw new ApiError(400, 'ARQUIVO_AUSENTE', 'Envie um arquivo no campo file.');
  }
  if (!allowedExtensions.has(file.mimetype) || !hasValidSignature(file)) {
    throw new ApiError(400, 'TIPO_DE_ARQUIVO_INVALIDO', 'O conteúdo do arquivo não corresponde ao formato informado.');
  }
  const extension = allowedExtensions.get(file.mimetype) ?? path.extname(file.originalname).toLowerCase();
  const objectPath = `${ownerId}/${randomUUID()}${extension}`;
  const client = getSupabaseAdmin();
  const { error } = await client.storage.from(bucket).upload(objectPath, file.buffer, { contentType: file.mimetype, upsert: false });
  if (error) {
    throw new ApiError(502, 'FALHA_NO_STORAGE', 'Não foi possível armazenar o arquivo.');
  }
  if (!publicFile) {
    return { path: objectPath };
  }
  return { path: objectPath, url: client.storage.from(bucket).getPublicUrl(objectPath).data.publicUrl };
}

export async function deleteFile(bucket, objectPath) {
  if (!objectPath) {return;}
  const { error } = await getSupabaseAdmin().storage.from(bucket).remove([objectPath]);
  if (error) {
    throw new ApiError(502, 'FALHA_NO_STORAGE', 'Não foi possível remover o arquivo armazenado.');
  }
}

export async function createSignedUrl(bucket, objectPath) {
  const { data, error } = await getSupabaseAdmin().storage.from(bucket).createSignedUrl(objectPath, getEnv().SIGNED_URL_TTL_SECONDS);
  if (error) {
    throw new ApiError(502, 'FALHA_NO_STORAGE', 'Não foi possível gerar o acesso temporário.');
  }
  return data.signedUrl;
}
