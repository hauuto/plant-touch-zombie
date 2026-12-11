"""Backbone đóng băng để trích đặc trưng (dùng chung cho feature_lopo.py và web_app.py).

Tên backbone:
  resnet50 | efficientnet_b0 | vit_b_16 (torchvision, ImageNet)
  hf:facebook/dinov2-small | hf:facebook/dinov2-base  (Hugging Face transformers, cần PYTHONPATH có transformers)
  none (chỉ dùng đặc trưng hình học)
"""
import torch
from torchvision import models


class Backbone(torch.nn.Module):
    def __init__(self, name, revision=None):
        super().__init__()
        self.name, self.hf = name, name.startswith("hf:")
        if self.hf:
            from transformers import AutoModel
            self.net = AutoModel.from_pretrained(name[3:], revision=revision)
        elif name == "resnet50":
            self.net = models.resnet50(weights="DEFAULT"); self.net.fc = torch.nn.Identity()
        elif name == "efficientnet_b0":
            self.net = models.efficientnet_b0(weights="DEFAULT"); self.net.classifier = torch.nn.Identity()
        elif name == "vit_b_16":
            self.net = models.vit_b_16(weights="DEFAULT"); self.net.heads = torch.nn.Identity()
        else:
            raise SystemExit(f"backbone không hỗ trợ: {name}")
        self.eval()

    @torch.no_grad()
    def forward(self, x):
        if self.hf:  # DINOv2: [CLS] + trung bình patch token
            h = self.net(pixel_values=x).last_hidden_state
            return torch.cat([h[:, 0], h[:, 1:].mean(1)], 1)
        return self.net(x).flatten(1)


def build_backbone(name, device, revision=None):
    return None if name == "none" else Backbone(name, revision=revision).to(device)
