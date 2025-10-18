#!/usr/bin/env python3
"""
DocHub MCP Server - HTTP version for web integration
"""

import asyncio
import logging
import os
from pathlib import Path
from typing import Any, Dict, List, Optional
import json

from fastapi import FastAPI, HTTPException, UploadFile, File, Form, Depends
from fastapi.middleware.cors import CORSMiddleware
from fastapi.responses import JSONResponse
import uvicorn

from auth.jwt_handler import JWTHandler
from clients.dochub_client import DocHubClient
from tools.email_tools import EmailTools
from tools.document_tools import DocumentTools
from tools.excel_tools import ExcelTools
from tools.file_tools import FileTools
from tools.dashboard_tools import DashboardTools
from utils.config import Config
from utils.logger import setup_logger

# Initialize logger
logger = setup_logger(__name__)

# Initialize FastAPI app
app = FastAPI(title="DocHub MCP Server", version="1.0.0")

# Add CORS middleware
app.add_middleware(
    CORSMiddleware,
    allow_origins=["http://localhost:5173", "http://localhost:3000"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

# Initialize components
config = Config()
jwt_handler = JWTHandler(config)
dochub_client = DocHubClient(config, jwt_handler)

# Initialize tool modules
email_tools = EmailTools(dochub_client, config)
document_tools = DocumentTools(dochub_client, config)
excel_tools = ExcelTools(dochub_client, config)
file_tools = FileTools(dochub_client, config)
dashboard_tools = DashboardTools(dochub_client, config)

# Combine all tools
all_tools = {
    **email_tools.get_tools(),
    **document_tools.get_tools(),
    **excel_tools.get_tools(),
    **file_tools.get_tools(),
    **dashboard_tools.get_tools(),
}

def validate_token(token: str = Form(...)):
    """Validate JWT token"""
    try:
        jwt_handler.validate_token(token)
        return token
    except Exception as e:
        raise HTTPException(status_code=401, detail=f"Invalid token: {str(e)}")

@app.get("/health")
async def health_check():
    """Health check endpoint"""
    return {"status": "healthy", "tools": len(all_tools)}

@app.get("/tools")
async def list_tools():
    """List all available tools"""
    return {"tools": list(all_tools.keys())}

@app.post("/chat")
async def chat_endpoint(
    message: str = Form(...),
    token: str = Depends(validate_token),
    files: List[UploadFile] = File(None)
):
    """Main chat endpoint for processing user messages"""
    try:
        # Save uploaded files temporarily
        file_paths = []
        if files:
            for file in files:
                if file.filename:
                    # Validate file type
                    if not config.is_allowed_file_type(file.filename):
                        raise HTTPException(
                            status_code=400, 
                            detail=f"File type not allowed: {file.filename}"
                        )
                    
                    # Save file
                    file_path = Path(config.TEMP_FILE_PATH) / file.filename
                    file_path.parent.mkdir(exist_ok=True)
                    
                    with open(file_path, "wb") as buffer:
                        content = await file.read()
                        buffer.write(content)
                    
                    file_paths.append(str(file_path))
                    logger.info(f"Saved uploaded file: {file_path}")

        # Check for confirmation responses
        if message.lower().strip() in ["yes", "confirm", "yes, proceed", "proceed", "go ahead"]:
            # Handle confirmation - this would need to be stored in session/cache
            # For now, we'll just process the message normally
            pass
        elif message.lower().strip() in ["no", "cancel", "stop"]:
            return {"response": "❌ Action cancelled. How else can I help you?"}

        # Process message with AI agent
        response = await process_message(message, token, file_paths)
        
        return {"response": response}
        
    except Exception as e:
        logger.error(f"Error processing chat message: {str(e)}")
        raise HTTPException(status_code=500, detail=str(e))

async def process_message(message: str, token: str, file_paths: List[str]) -> str:
    """Process user message using AI agent and return response"""
    
    try:
        # Initialize AI agent (try LLM first, fallback to rules)
        from agents.llm_agent import LLMAgent
        agent = LLMAgent(dochub_client, jwt_handler, config)
        
        # Process message with AI agent
        response = await agent.process_message(message, token, file_paths)
        return response
        
    except Exception as e:
        logger.error(f"Error in AI agent processing: {str(e)}")
        return f"I encountered an error processing your request: {str(e)}\n\nPlease try rephrasing your request or contact support if the issue persists."

if __name__ == "__main__":
    # Ensure temp directory exists
    temp_path = Path(config.TEMP_FILE_PATH)
    temp_path.mkdir(exist_ok=True)
    
    logger.info(f"Starting DocHub MCP HTTP Server on port {config.MCP_SERVER_PORT}")
    logger.info(f"Available tools: {list(all_tools.keys())}")
    
    uvicorn.run(
        "server_http:app",
        host="0.0.0.0",
        port=config.MCP_SERVER_PORT,
        reload=True,
        log_level="info"
    )
