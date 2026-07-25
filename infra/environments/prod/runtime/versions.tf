terraform {
  required_version = ">= 1.10.0"

  backend "s3" {}

  required_providers {
    aws = {
      source  = "hashicorp/aws"
      version = "~> 6.0"
    }
  }
}

provider "aws" {
  region              = var.runtime_region
  allowed_account_ids = ["045444243386"]

  default_tags {
    tags = local.tags
  }
}

provider "aws" {
  alias               = "autoscaling"
  region              = var.runtime_region
  allowed_account_ids = ["045444243386"]

  default_tags {
    tags = local.tags
  }
}
