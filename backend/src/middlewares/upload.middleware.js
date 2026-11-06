import multer from 'multer';
import { getEnv } from '../config/env.js';
import { ApiError } from '../utils/api-error.js';

const imageTypes = new Set(['image/jpeg', 'image/png', 'image/webp']);
const resumeTypes = new Set(['application/pdf', 'application/msword', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document']);

function uploader(types, label) {
  return multer({
    storage: multer.memoryStorage(),
    limits: { fileSize: getEnv().MAX_UPLOAD_SIZE_MB * 1024 * 1024, files: 1 },
    fileFilter: (_req, file, callback) => {
      if (!types.has(file.mimetype)) {
        return callback(new ApiError(400, 'TIPO_DE_ARQUIVO_INVALIDO', `Formato de ${label} não permitido.`));
      }
      return callback(null, true);
    }
  }).single('file');
}

export const uploadImage = () => uploader(imageTypes, 'imagem');
export const uploadResume = () => uploader(resumeTypes, 'currículo');
