"""
Configuration management for DocHub MCP Server
"""

import os
from pathlib import Path
from typing import List
from dotenv import load_dotenv

class Config:
    """Configuration class for DocHub MCP Server"""
    
    def __init__(self):
        # Load environment variables
        env_path = Path(__file__).parent.parent / ".env"
        if env_path.exists():
            load_dotenv(env_path)
        
        # DocHub API Configuration
        self.DOCHUB_API_URL = os.getenv("DOCHUB_API_URL", "http://localhost:5000/api")
        self.JWT_SECRET = os.getenv("JWT_SECRET", "your_jwt_secret_here")
        self.JWT_ISSUER = os.getenv("JWT_ISSUER", "DocHub")
        self.JWT_AUDIENCE = os.getenv("JWT_AUDIENCE", "DocHubUsers")
        
        # MCP Server Configuration
        self.MCP_SERVER_PORT = int(os.getenv("MCP_SERVER_PORT", "3100"))
        self.TEMP_FILE_PATH = os.getenv("TEMP_FILE_PATH", "./temp_uploads")
        self.LOG_LEVEL = os.getenv("LOG_LEVEL", "INFO")
        
        # File Upload Configuration
        self.MAX_FILE_SIZE_MB = int(os.getenv("MAX_FILE_SIZE_MB", "50"))
        self.ALLOWED_FILE_TYPES = os.getenv("ALLOWED_FILE_TYPES", ".xlsx,.xls,.docx,.pdf,.jpg,.jpeg,.png").split(",")
        
        # Ensure temp directory exists
        Path(self.TEMP_FILE_PATH).mkdir(exist_ok=True)
    
    def is_allowed_file_type(self, filename: str) -> bool:
        """Check if file type is allowed"""
        if not filename:
            return False
        
        file_ext = Path(filename).suffix.lower()
        return file_ext in [ext.lower() for ext in self.ALLOWED_FILE_TYPES]
    
    def get_max_file_size_bytes(self) -> int:
        """Get max file size in bytes"""
        return self.MAX_FILE_SIZE_MB * 1024 * 1024

