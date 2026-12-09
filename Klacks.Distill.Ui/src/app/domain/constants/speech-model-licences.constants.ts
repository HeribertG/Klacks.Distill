// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechModelLicence } from '../models/licences/speech-model-licence.interface';

export const SPEECH_MODEL_LICENCES: readonly SpeechModelLicence[] = [
  {
    id: 'parakeet',
    name: 'Parakeet TDT 0.6B v3 (int8)',
    author: 'NVIDIA Corporation',
    licence: 'CC-BY-4.0',
    modelUrl: 'https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3',
    licenceUrl: 'https://creativecommons.org/licenses/by/4.0/',
  },
  {
    id: 'supertonic',
    name: 'Supertonic 3 (int8)',
    author: 'Supertone Inc.',
    licence: 'BigScience OpenRAIL-M',
    modelUrl: 'https://huggingface.co/Supertone/supertonic-3',
    licenceUrl: 'https://www.licenses.ai/ai-pubs-open-rails-vz1',
  },
];
