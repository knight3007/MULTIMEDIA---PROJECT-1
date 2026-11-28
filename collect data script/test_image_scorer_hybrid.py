import math
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

import torch
from PIL import Image

from image_scorer import SiglipImageScorer


class FakeEncoder:
    def __init__(self, output):
        self.output = output
        self.moved = []

    def to(self, device):
        self.moved.append(device)
        return self

    def __call__(self, **kwargs):
        return SimpleNamespace(pooler_output=self.output)


class FakeModel:
    def __init__(self):
        self.vision_model = FakeEncoder(torch.tensor([[1., 0.], [0., 1.]]))
        self.text_model = FakeEncoder(torch.tensor([[1., 0.]]))
        self.logit_scale = torch.tensor(math.log(2.))
        self.logit_bias = torch.tensor(.25)
        self.moved = []

    def to(self, device):
        self.moved.append(device)
        return self

    def eval(self):
        return self

    def __call__(self, **kwargs):
        return SimpleNamespace(logits_per_text=torch.tensor([[7., 5.]]))


class HybridScorerTests(unittest.TestCase):
    def test_hybrid_formula_order_and_placement(self):
        model = FakeModel()
        processor = lambda **kwargs: {"pixel_values": torch.zeros(2, 1), "input_ids": torch.ones(1, 1)}
        transformers = SimpleNamespace(
            AutoModel=SimpleNamespace(from_pretrained=lambda *args, **kwargs: model),
            AutoProcessor=SimpleNamespace(from_pretrained=lambda *args, **kwargs: processor))
        with tempfile.TemporaryDirectory() as folder:
            paths = [Path(folder) / f"{i}.png" for i in range(2)]
            for path in paths:
                Image.new("RGB", (2, 2)).save(path)
            with patch.dict("sys.modules", {"transformers": transformers}), \
                    patch.object(torch.cuda, "is_available", return_value=True), \
                    patch.object(torch.Tensor, "cuda", lambda tensor: tensor):
                hybrid = SiglipImageScorer(device="cuda", dtype="auto")
                scores = hybrid.score_batch("word", paths)
                self.assertEqual(hybrid.mode, "hybrid")
                self.assertEqual(hybrid.dtype, torch.float32)
                self.assertEqual(model.moved, [])
                self.assertEqual(model.vision_model.moved, ["cuda"])
                self.assertEqual(model.text_model.moved, [])
                self.assertEqual([entry.score for entry in scores], [2.25, .25])

                explicit = SiglipImageScorer(device="cuda", dtype="float16")
                self.assertEqual(explicit.mode, "full")
                self.assertEqual(explicit.dtype, torch.float16)
                self.assertEqual(model.moved, ["cuda"])
                with patch.object(torch.Tensor, "to", lambda tensor, device: tensor):
                    self.assertEqual([entry.score for entry in explicit.score_batch("word", paths)], [7., 5.])


if __name__ == "__main__":
    unittest.main()
