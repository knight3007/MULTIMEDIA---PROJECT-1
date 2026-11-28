"""Offline matrix scoring checks with fake processor and model."""
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

import torch
from PIL import Image

from image_scorer import SiglipImageScorer


class MatrixTests(unittest.TestCase):
    def test_hybrid_matrix_uses_all_text_rows(self):
        with tempfile.TemporaryDirectory() as folder:
            paths = [Path(folder) / f"{i}.png" for i in range(2)]
            for path in paths:
                Image.new("RGB", (2, 2)).save(path)

            class Encoder:
                def __init__(self, values):
                    self.values = values

                def __call__(self, **kwargs):
                    return SimpleNamespace(pooler_output=self.values)

            scorer = object.__new__(SiglipImageScorer)
            scorer.processor = lambda **kwargs: {"input_ids": torch.ones(2, 1), "pixel_values": torch.zeros(2, 1)}
            scorer.model = SimpleNamespace(vision_model=Encoder(torch.eye(2)), text_model=Encoder(torch.eye(2)),
                                           logit_scale=torch.tensor(0.), logit_bias=torch.tensor(0.))
            scorer.mode, scorer.device, scorer.torch = "hybrid", "cuda", torch
            with patch.object(torch.Tensor, "cuda", lambda tensor: tensor):
                self.assertEqual(scorer.score_matrix(["first", "second"], paths), [[1., 0.], [0., 1.]])

    def test_full_matrix_shape_and_unchanged_single_text_batch(self):
        with tempfile.TemporaryDirectory() as folder:
            paths = [Path(folder) / f"{i}.png" for i in range(2)]
            for path in paths:
                Image.new("RGB", (2, 2)).save(path)
            calls = []

            def processor(**kwargs):
                calls.append((kwargs["text"], len(kwargs["images"]), kwargs["padding"]))
                return {"input_ids": torch.ones(len(kwargs["text"]), 1),
                        "pixel_values": torch.zeros(len(kwargs["images"]), 1)}

            class Model:
                def __call__(self, **inputs):
                    rows = [[7., 5.], [3., 9.]] if len(inputs["input_ids"]) == 2 else [[7., 5.]]
                    return SimpleNamespace(logits_per_text=torch.tensor(rows))

            scorer = object.__new__(SiglipImageScorer)
            scorer.processor, scorer.model, scorer.mode, scorer.device, scorer.torch = processor, Model(), "full", "cpu", torch
            self.assertEqual(scorer.score_matrix(["first", "second"], paths), [[7., 5.], [3., 9.]])
            self.assertEqual([result.score for result in scorer.score_batch("first", paths)], [7., 5.])
            self.assertEqual(calls, [(["first", "second"], 2, "max_length"), (["first"], 2, "max_length")])
            self.assertEqual(scorer.score_matrix(["first", "second"], []), [[], []])


if __name__ == "__main__":
    unittest.main()
